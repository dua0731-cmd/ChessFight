using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // R1178: what a section's court is made of (SectionCourt). One folder a court, Resources/PawnRushCourts/<id>/, with
    // <id>_Layout.json written by ArtSource/PawnRush/Courts/*.py: the pieces (this court's own models, and parts of the
    // models the section itself is dressed with), the bodies, the lamps, the banners and the look of the floor.
    //
    // The court's frame is the mini-game's: the origin on the section's exit, the way on +z, x -22..22 between the walls,
    // the teams' gates in the wall at z 24..30, the way out at z 36. A model hangs as every other in this game (under a
    // pivot turned 180 degrees about y: Blender x, y, z = the court's x, z, y).
    //
    // Pictures only, but the bodies: a picture never collides, so nothing goes on the wire and every PC builds the same
    // court from the same round. A part the section's own FBX already has is taken from there by name (its mesh shared),
    // so a court costs memory only for what is new in it.
    public static class SectionCourtKit
    {
        public const string Folder = "PawnRushCourts/", PicturesName = "Pictures";
        public const string StoneName = "Stone";

        [Serializable]
        public sealed class Layout
        {
            public string id = "";
            public string place = "";                       // what the court is called (Korean), on the mini-game's card
            public bool indoor;                             // a ceiling over it: lit by its own lamps, no sun inside
            public string[] opens = new string[0];          // things of the section, by name, that shut its way out off from the court
            public Blind[] blinds = new Blind[0];
            public Trim[] trims = new Trim[0];
            public Shift[] shifts = new Shift[0];
            public Slot[] materials = new Slot[0];
            public Piece[] pieces = new Piece[0];
            public Body[] bodies = new Body[0];
            public Lamp[] lamps = new Lamp[0];
            public Banner[] banners = new Banner[0];
            public Flag[] flags = new Flag[0];
            public Horse[] horses = new Horse[0];
            public Person[] people = new Person[0];
            public Fire[] fires = new Fire[0];
            public Sky[] skies = new Sky[0];
            public Pennant pennant = new Pennant();
            public Floor floor = new Floor();
            public Post signPost = new Post();
            public float shade;                             // how high the front's stand-in for the shadow map is (0: none; Shade)
        }

        // A material slot of the models: the name it has in Blender, and the Unity material (a Resources path) it takes.
        [Serializable]
        public sealed class Slot
        {
            public string slot = "", file = "";
            public float[] tile = new float[0];             // the picture's repeats a metre, where the model's UVs are metres
            public float[] tint = new float[0];             // multiplies the material's colour (r, g, b)
        }

        [Serializable]
        public sealed class Piece
        {
            public string name = "", model = "";            // Resources path without its ending
            public string part = "";                        // only the nodes whose names begin so (a|b: either); "" = the whole model
            public string skip = "";                        // but not these
            public string skin = "";                        // the texture set beside a kit model of the section's (FlagDrillYardDressing.Skin)
            public float[] at = new float[3];
            public float yaw;
            public float[] scale = new float[0];            // one number, or x, y, z (x < 0: mirrored)
            public float[] pivot = new float[0];            // the point of the model, in its own hung frame, that stands on `at`
            public float cull;                              // not drawn under this much of the screen's height
            public float lod;                               // its LOD1 under this much (0: a quarter)
            public bool still;                              // casts no shadow
            public bool sway;                               // its cloth (its "_cloth" nodes) sways (the stables' banners, KnightStablesSway)
            public string games = "";                       // only with these mini-games ("CD"), or not with them ("-A")
            public int when;                                // 0 always, 1 only with a mini-game in the court, 2 only without
            public int passage;                             // R1192: 1 only with a course after it, in the passage there; 2 only without one
            public bool solid;                              // the follow camera stops at it as it is drawn (R1127 ⑦; Stone)
            public float[] axis = new float[0];             // a wheel or a pendulum: turns about `at` round this (SectionCourtWorks)
            public float step, swing;                       // degrees on with every tick of the tower's clock; degrees to either side
        }

        [Serializable]
        public sealed class Body
        {
            public string name = "";
            public float[] min = new float[3], max = new float[3];
            public bool floor, unseen;                      // walked on; the camera looks through it
            public int when;
            public float shade;                             // it stands in the sun's way too, this much smaller all round (0: no; Shade)
        }

        [Serializable]
        public sealed class Lamp
        {
            public float[] at = new float[3];
            public float range = 10f, light = 1.4f;         // light 0: a flame only
            public float flame;                             // the flame's height in metres, 0: none
            public float[] color = new float[0];
            public int passage;                             // R1192: 1 in the passage behind the court only
        }

        // A cloth on a wall, which is behind it: it looks and ripples along its own +z.
        [Serializable]
        public sealed class Banner
        {
            public float[] at = new float[3];               // the middle of its top edge
            public float yaw, width = 1.2f, height = 3f;
            public string fabric = "";                      // a Resources path
        }

        // A flag on a mast, flying along its own +x (the flag drill yard's cloth and wind, FlagDrillYardFlags).
        [Serializable]
        public sealed class Flag
        {
            public float[] at = new float[3];               // the upper corner at the mast
            public float yaw, length = 4f, height = 2.5f;
            public string fabric = "";
        }

        // One of the section's own rigged people, on a looped clip of theirs, looking along its own +z.
        [Serializable]
        public sealed class Person
        {
            public string model = "", skin = "", clip = "";
            public float[] at = new float[3];
            public float yaw, time;                         // where in the clip it starts
        }

        // The sky on a wall across the view (SectionCourtSky): what stands behind it is not seen. It looks at the court (-z).
        [Serializable]
        public sealed class Sky
        {
            public float[] min = new float[3], max = new float[3];   // its lower left and its upper right corner, at one z
        }

        // Room beside the section that is built up now: its dressing lays coping stones along every open edge of a wall, and
        // no court is to begin with a kerb.
        [Serializable]
        public sealed class Blind
        {
            public string under = "";                       // the object of the section it belongs to
            public float[] min = new float[3], max = new float[3];
        }

        // A horse of the carriage yard in a stall of its court, looking out (MewsHorse), nose to its own +z.
        [Serializable]
        public sealed class Horse
        {
            public float[] at = new float[3];
            public float yaw;
            public int coat, seed;                          // YardHorse.Coat; when it tosses its head
        }

        // A burning hearth (the banquet hall's, BanquetHearthFires), its bed along its own z, the room on its -x.
        [Serializable]
        public sealed class Fire
        {
            public float[] at = new float[3];
            public float yaw;
        }

        // A thing of the section that stands through its exit's plane into the court (the backs of its end wall's windows):
        // pressed flat along the way, so that it ends at `to`. Where two names fit a node, the first in the list counts.
        [Serializable]
        public sealed class Trim
        {
            public string name = "";                        // the nodes whose names begin so
            public float to;
        }

        // A thing of the section with a face in one plane with another's where only the court shows them both (the two
        // halves of a doorway's wall, once hidden by a corridor's): a hair aside, so that they do not flicker.
        [Serializable]
        public sealed class Shift
        {
            public string name = "";                        // the nodes whose names begin so
            public float[] by = new float[0];               // metres, in the exit's frame
            public float[] grow = new float[0];             // and so much larger about the exit's point (x, y, z)
        }

        // The two team pennants over the teams' gates.
        [Serializable]
        public sealed class Pennant
        {
            public float[] at = new float[0];               // of the black team's gate (x > 0); none: no pennants
            public float width = 2f, height = 1.6f;
        }

        // What the mini-game's name board hangs in (one before each station): a model whose board middle is its origin.
        [Serializable]
        public sealed class Post
        {
            public string model = "", part = "";
        }

        [Serializable]
        public sealed class Floor
        {
            public string pattern = "running";              // grid, running, ashlar, checker, diagonal
            public float[] slab = { 1.2f, .8f };            // across the way, along it
            public float joint = .02f, bevel = .015f, sink = .02f;
            public string[] stones = new string[0];         // the slabs' materials (Resources paths), mixed or by turns
            public string[] raised = new string[0];         // the teams' own floors', where they are not of the same
            public string border = "";                      // the course round each floor (none: no border)
            public float borderWidth = .5f;
            public string grout = "", curb = "", pit = "";  // between the slabs; the steps' edges; the walls of a hole in the floor
            public float uv = 1f, curbUv = 1f;              // the pictures' repeats a metre (before the material's own tiling)
            public float curbWidth = .34f, curbLength = 1.25f, pitDepth = 1.6f;
            public string carpet = "", carpetEdge = "";     // the runner up the middle to the closed gate
            public float carpetHalf = 1.1f, carpetEdgeWidth = .14f, carpetUv = 1f;
            public string inlay = "";                       // a second material the pattern may use (checker)
            // R1192, in a passage (SectionPassage): the stone it lends the chessboard (none: its slabs'), and where the
            // course's own floor begins (0: at the passage's end)
            public string board = "";
            public float end;
        }

        static readonly Dictionary<string, Layout> layouts = new Dictionary<string, Layout>();
        static readonly Dictionary<string, Material> resources = new Dictionary<string, Material>();
        static readonly Dictionary<string, Material> gardens = new Dictionary<string, Material>();
        static readonly Dictionary<string, Material> variants = new Dictionary<string, Material>();

        // Where a slot the layout does not name is looked for, by its name.
        static readonly string[] MaterialFolders =
        {
            Folder + "Materials/", "PawnRushCarriageYard/Materials/", "PawnRushMiniGames/Materials/",
            "PawnRushCorridors/Materials/", "BanquetHall/Materials/", "",
        };

        public static Layout Load(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (layouts.TryGetValue(id, out var layout)) return layout;
            var text = Resources.Load<TextAsset>(Folder + id + "/" + id + "_Layout");
            layout = text != null ? JsonUtility.FromJson<Layout>(text.text) : null;
            if (layout == null) Debug.LogWarning("[구간 끝 공간] 배치를 불러오지 못했습니다: Resources/" + Folder + id + "/" + id + "_Layout.json - 통로와 미니게임 방을 그대로 씁니다");
            layouts[id] = layout;
            return layout;
        }

        // ------------------------------------------------------------------------------------------- pieces
        // game: the letter of the mini-game in the court ('A'..'J'), or 0 with none.
        public static Transform Pictures(Transform court, Layout layout, char game)
        {
            var root = Group(court, PicturesName);
            var slots = SlotMap(layout);
            foreach (var piece in layout.pieces)
                if (piece != null && piece.passage != 1 && Wanted(piece.when, game) && ForGame(piece.games, game))
                    Put(piece.solid ? Stone(root) : root, piece, slots);
            Cloths(root, layout);
            foreach (var sky in layout.skies)
                if (sky != null) SectionCourtSky.Make(root, V(sky.min), V(sky.max));
            if (game != 0 && layout.pennant != null && layout.pennant.at != null && layout.pennant.at.Length == 3)
                for (int team = 0; team < 2; team++)
                {
                    var at = V(layout.pennant.at);
                    if (team == Teams.White) at.x = -at.x;
                    MiniGameFixtures.Pennant(root, "Team pennant " + team, at, layout.pennant.width, layout.pennant.height, MiniGamePalaceArt.TeamColor(team));
                }
            return root;
        }

        // R1127 ⑦: the pieces that stand proud of the mini-game's undrawn walls (the palace front, what frames the way in, the
        // corridor behind the doors) hang under one holder of their own, which makes camera-only shells of them (CameraShells):
        // the follow camera went into their stone.
        static Transform Stone(Transform pictures)
        {
            var stone = pictures.Find(StoneName);
            if (stone != null) return stone;
            stone = Group(pictures, StoneName);
            stone.gameObject.AddComponent<CameraShells>();
            return stone;
        }

        // One piece in its place, set going where it is a wheel or a pendulum.
        public static Transform Put(Transform root, Piece piece, Dictionary<string, Slot> slots)
        {
            var hung = Hang(root, piece, slots);
            if (hung == null || piece.axis == null || piece.axis.Length != 3) return hung;
            if (!root.TryGetComponent<SectionCourtWorks>(out var works)) works = root.gameObject.AddComponent<SectionCourtWorks>();
            works.Add(hung, V(piece.axis), piece.step, piece.swing);
            return hung;
        }

        // The banners and flags: boxes with the flag drill yard's names for its own, which its cloth takes by name.
        static void Cloths(Transform root, Layout layout)
        {
            if (layout.banners.Length + layout.flags.Length == 0) return;
            var all = Group(root, "Cloths");
            Transform Cloth(string name, float[] at, float yaw, string fabric, Vector3 middle, Vector3 size)
            {
                var material = Resource(fabric);
                if (material == null) return null;
                var holder = Group(all, name, V(at));
                holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
                var box = MiniGameParts.Part(holder, PrimitiveType.Cube, middle, size, material);
                box.name = name;
                return holder;
            }
            foreach (var banner in layout.banners)
                if (banner != null)
                    Cloth("FDY gallery banner", banner.at, banner.yaw, banner.fabric, new Vector3(0f, -banner.height * .5f, .03f), new Vector3(banner.width, banner.height, .03f));
            foreach (var flag in layout.flags)
            {
                if (flag == null) continue;
                var mast = Cloth("FDY king's standard", flag.at, flag.yaw, flag.fabric, new Vector3(flag.length * .5f, -flag.height * .5f, 0f), new Vector3(flag.length, flag.height, .03f));
                if (mast != null) Group(mast, "FDY king's flagpole");
            }
            all.gameObject.AddComponent<FlagDrillYardFlags>().Collect();
        }

        static bool Wanted(int when, char game) => when == 0 || when == 1 && game != 0 || when == 2 && game == 0;

        static bool ForGame(string games, char game)
        {
            if (string.IsNullOrEmpty(games) || game == 0) return true;
            return games[0] == '-' ? games.IndexOf(game) < 0 : games.IndexOf(game) >= 0;
        }

        // The parts of a model as objects of their own: each drawn mesh of the model that the piece names, its mesh shared,
        // its materials the Unity ones, its LODs in one group.
        public static Transform Hang(Transform root, Piece piece, Dictionary<string, Slot> slots)
        {
            var model = Resources.Load<GameObject>(piece.model);
            if (model == null)
            {
                Debug.LogWarning("[구간 끝 공간] 모델을 불러오지 못했습니다: Resources/" + piece.model + ".fbx");
                return null;
            }
            var holder = Group(root, string.IsNullOrEmpty(piece.name) ? model.name : piece.name, V(piece.at));
            holder.localRotation = Quaternion.Euler(0f, piece.yaw, 0f);
            holder.localScale = Scale(piece.scale);
            var turn = Group(holder, "Model", piece.pivot != null && piece.pivot.Length == 3 ? -V(piece.pivot) : Vector3.zero);
            turn.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var parts = string.IsNullOrEmpty(piece.part) ? null : piece.part.Split('|');
            var skips = string.IsNullOrEmpty(piece.skip) ? null : piece.skip.Split('|');
            var levels = new List<Renderer>[3];
            for (int i = 0; i < 3; i++) levels[i] = new List<Renderer>();
            var perPart = new Dictionary<string, Renderer[]>();
            var skin = Skin(piece.skin);
            foreach (var source in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter = source.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null || !Named(source.transform, model.transform, parts, true)
                    || Named(source.transform, model.transform, skips, false)) continue;
                var go = new GameObject(source.name, typeof(MeshFilter), typeof(MeshRenderer));
                var t = go.transform;
                t.SetParent(turn, false);
                Place(t, source.transform);
                go.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var renderer = go.GetComponent<MeshRenderer>();
                var materials = source.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (skin != null) materials[i] = skin;
                    else if (materials[i] != null) materials[i] = MaterialOf(materials[i], slots);
                renderer.sharedMaterials = materials;
                if (piece.still) renderer.shadowCastingMode = ShadowCastingMode.Off;
                if (piece.sway && source.name.EndsWith("_cloth", StringComparison.Ordinal)) go.AddComponent<KnightStablesSway>();
                int level = Level(source.name, out string part);
                if (!perPart.TryGetValue(part, out var of)) perPart[part] = of = new Renderer[3];
                of[Mathf.Clamp(level, 0, 2)] = renderer;
            }
            bool lods = false;
            foreach (var of in perPart.Values)
            {
                Renderer last = null;
                for (int i = 0; i < 3; i++)
                {
                    if (of[i] != null) { if (i > 0) lods = true; last = of[i]; }
                    if (last != null) levels[i].Add(last);
                }
            }
            if (lods || piece.cull > 0f)
            {
                var group = holder.gameObject.AddComponent<LODGroup>();
                float near = piece.lod > 0f ? piece.lod : .25f, gone = Mathf.Min(piece.cull, near * .5f);
                bool three = false;
                foreach (var of in perPart.Values) three |= of[2] != null;
                var set = new List<LOD>();
                if (!lods) set.Add(new LOD(Mathf.Max(gone, .0001f), levels[0].ToArray()));
                else
                {
                    set.Add(new LOD(near, levels[0].ToArray()));
                    if (three) set.Add(new LOD(Mathf.Max(near * .35f, gone * 1.5f), levels[1].ToArray()));
                    set.Add(new LOD(Mathf.Max(gone, .0001f), levels[three ? 2 : 1].ToArray()));
                }
                group.SetLODs(set.ToArray());
                group.RecalculateBounds();
            }
            return holder;
        }

        // Is the node, or one it hangs under, named by one of these beginnings (null: `none`).
        static bool Named(Transform node, Transform root, string[] names, bool none)
        {
            if (names == null) return none;
            for (var t = node; t != null; t = t.parent)
            {
                foreach (var n in names)
                    if (n.Length > 0 && t.name.StartsWith(n, StringComparison.Ordinal)) return true;
                if (t == root) break;
            }
            return false;
        }

        // A node's place in its model (the model's own turn and size at its root included), on an object right under the pivot.
        static void Place(Transform to, Transform node)
        {
            var p = node.localPosition;
            var r = node.localRotation;
            var s = node.localScale;
            for (var up = node.parent; up != null; up = up.parent)
            {
                p = up.localPosition + up.localRotation * Vector3.Scale(up.localScale, p);
                r = up.localRotation * r;
                s = Vector3.Scale(up.localScale, s);
            }
            to.localPosition = p;
            to.localRotation = r;
            to.localScale = s;
        }

        static readonly Regex LodName = new Regex(@"_LOD(\d)$");

        static int Level(string name, out string part)
        {
            var m = LodName.Match(name);
            part = m.Success ? name.Substring(0, m.Index) : name;
            return m.Success ? m.Groups[1].Value[0] - '0' : 0;
        }

        // ---------------------------------------------------------------------------------------- materials
        public static string Clean(string name) => Regex.Replace((name ?? "").Replace(" (Instance)", ""), "[^A-Za-z0-9]+", "_").Trim('_');

        public static Dictionary<string, Slot> SlotMap(Layout layout)
        {
            var map = new Dictionary<string, Slot>(StringComparer.OrdinalIgnoreCase);
            foreach (var slot in layout.materials)
                if (slot != null) map[Clean(slot.slot)] = slot;
            return map;
        }

        // The Unity material of a model's slot: the layout's, else one of the same name. The garden's (GC_) come through its
        // own look (weathered stone, R480), so that a court there is of the same stone as the garden's walls.
        static Material MaterialOf(Material imported, Dictionary<string, Slot> slots)
        {
            string name = Clean(imported.name);
            if (slots != null && slots.TryGetValue(name, out var slot)) return Slotted(slot) ?? imported;
            if (name.StartsWith("GC_", StringComparison.Ordinal)) return RoyalWaterGardenBuilder.ConceptMaterial(imported, gardens);
            foreach (var folder in MaterialFolders)
            {
                var found = Resource(folder + name, true);
                if (found != null) return found;
            }
            return imported;
        }

        static readonly Dictionary<string, Material> skins = new Dictionary<string, Material>();

        static Material Skin(string model)
        {
            if (string.IsNullOrEmpty(model)) return null;
            if (skins.TryGetValue(model, out var made) && made != null) return made;
            made = FlagDrillYardDressing.Skin(model, model.Substring(model.LastIndexOf('/') + 1) + " (court)");
            if (made == null) Debug.LogWarning("[구간 끝 공간] 모델 그림을 불러오지 못했습니다: Resources/" + model + "_BaseColor");
            return skins[model] = made;
        }

        static Material Slotted(Slot slot)
        {
            var material = Resource(slot.file);
            if (material == null) return null;
            bool tiled = slot.tile != null && slot.tile.Length > 0, tinted = slot.tint != null && slot.tint.Length == 3;
            if (!tiled && !tinted) return material;
            string key = slot.file + "|" + string.Join(",", slot.tile ?? new float[0]) + "|" + string.Join(",", slot.tint ?? new float[0]);
            if (variants.TryGetValue(key, out var made) && made != null) return made;
            made = new Material(material) { name = material.name + " (court)" };
            if (tiled && made.HasProperty(BaseMap)) made.SetTextureScale(BaseMap, new Vector2(slot.tile[0], slot.tile.Length > 1 ? slot.tile[1] : slot.tile[0]));
            if (tinted)
                foreach (int colour in new[] { BaseColor, Tint })
                    if (made.HasProperty(colour)) made.SetColor(colour, made.GetColor(colour) * new Color(slot.tint[0], slot.tint[1], slot.tint[2], 1f));
            return variants[key] = made;
        }

        static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), BaseColor = Shader.PropertyToID("_BaseColor"), Tint = Shader.PropertyToID("_Tint");
        const string GardenMaterials = "PawnRushGardenConcept/Materials/";
        // R1192: the royal chapel's are made by its own look, not kept as files.
        const string ChapelMaterials = "ChapelLook/";

        // A material by its Resources path; a garden stone weathered, as on the garden's own walls.
        public static Material Resource(string path, bool quiet = false)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (path.StartsWith(ChapelMaterials, StringComparison.Ordinal)) return ChapelLook.Named(path.Substring(ChapelMaterials.Length));
            if (resources.TryGetValue(path, out var material) && material != null) return material;
            material = Resources.Load<Material>(path);
            if (material == null)
            {
                if (!quiet) Debug.LogWarning("[구간 끝 공간] 재질을 불러오지 못했습니다: Resources/" + path);
                return null;
            }
            if (path.StartsWith(GardenMaterials, StringComparison.Ordinal)) material = RoyalWaterGardenBuilder.ConceptMaterial(material, gardens);
            return resources[path] = material;
        }

        // ------------------------------------------------------------------------------------------- bodies, lamps
        public static void Bodies(Transform court, Layout layout, char game)
        {
            var root = Group(court, "Bodies");
            foreach (var body in layout.bodies)
                if (body != null && Wanted(body.when, game)) Box(root, body.name, V(body.min), V(body.max), body.floor, body.unseen);
        }

        public static GameObject Box(Transform parent, string name, Vector3 min, Vector3 max, bool floor, bool unseen = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (min + max) * .5f;
            go.AddComponent<BoxCollider>().size = max - min;
            if (floor) go.AddComponent<CourseFloor>();
            else go.AddComponent<NoClimbSurface>();
            if (unseen) go.AddComponent<Game.CameraSeeThrough>();
            return go;
        }

        static Material flame;

        // passage: those of the way on behind the court (R1192), else the court's own.
        public static void Lamps(Transform court, Layout layout, bool passage = false)
        {
            if (layout.lamps.Length == 0) return;
            var root = Group(court, "Lamps");
            foreach (var lamp in layout.lamps)
            {
                if (lamp == null || lamp.passage == 1 != passage) continue;
                var at = Group(root, "Lamp", V(lamp.at));
                if (lamp.flame > 0f)
                {
                    if (flame == null) flame = Resources.Load<Material>("PawnRushMiniGames/Materials/PR_Mid_Flame");
                    var fire = MiniGameParts.Part(at, PrimitiveType.Capsule, Vector3.zero, new Vector3(lamp.flame * .55f, lamp.flame * .5f, lamp.flame * .55f), flame);
                    fire.name = "Flame";
                    var drawn = fire.GetComponent<Renderer>();
                    drawn.shadowCastingMode = ShadowCastingMode.Off;
                    drawn.receiveShadows = false;
                    fire.AddComponent<FlameFlicker>();
                }
                if (lamp.light <= 0f) continue;
                var light = new GameObject("Light").AddComponent<Light>();
                light.transform.SetParent(at, false);
                light.type = LightType.Point;
                light.color = lamp.color != null && lamp.color.Length == 3 ? new Color(lamp.color[0], lamp.color[1], lamp.color[2]) : new Color(1f, .78f, .52f);
                light.range = lamp.range;
                light.intensity = lamp.light;
                light.shadows = LightShadows.None;
            }
        }

        // The morning sun stands behind the palace (GameSky.SunWay), whose front, twenty metres high with its towers, would put
        // the whole plaza in the shade. Its models cast no shadow; a battlemented wall of a height of our own, drawn to the
        // shadow map only, does: the front stands in the shade of its foot, and the teams' floors in the sun.
        // The same for a wall whose stones do cast: laid one by one, they let the sun through their joints and drew them in
        // light on the floor before the wall (the rampart's gate, seen in Unity 12-25). A plain box inside it closes them.
        public static void Shade(Transform court, Layout layout, char game)
        {
            const float South = 24.3f, North = 29.9f, Half = 22.6f, Merlon = 1.5f, Gap = 1.1f;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            void Block(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                int first = vertices.Count;
                for (int i = 0; i < 8; i++) vertices.Add(new Vector3((i & 1) == 0 ? x0 : x1, (i & 2) == 0 ? y0 : y1, (i & 4) == 0 ? z0 : z1));
                foreach (int k in new[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 }) triangles.Add(first + k);
            }
            if (layout.shade > 0f)
            {
                Block(-Half, Half, 0f, layout.shade, South, North);
                for (float x = -Half; x + Merlon <= Half + .01f; x += Merlon + Gap) Block(x, x + Merlon, layout.shade, layout.shade + 1.4f, South, South + .6f);
            }
            foreach (var body in layout.bodies)
            {
                if (body == null || body.shade <= 0f || !Wanted(body.when, game)) continue;
                Vector3 min = V(body.min) + Vector3.one * body.shade, max = V(body.max) - Vector3.one * body.shade;
                if (min.x < max.x && min.y < max.y && min.z < max.z) Block(min.x, max.x, min.y, max.y, min.z, max.z);
            }
            if (vertices.Count == 0) return;
            var mesh = new Mesh { name = "Court shade" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject("Court shade", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(court, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = Resource(Folder + "Materials/PRC_HallCarpet");
            renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            renderer.receiveShadows = false;
        }

        public static void Fires(Transform court, Layout layout)
        {
            if (layout.fires.Length == 0) return;
            var root = Group(court, "Fires");
            foreach (var fire in layout.fires)
            {
                if (fire == null) continue;
                var hearth = Group(root, "Hearth", V(fire.at));
                hearth.localRotation = Quaternion.Euler(0f, fire.yaw, 0f);
                hearth.gameObject.AddComponent<BanquetHearthFires>().Build(new[] { Vector3.zero });
            }
        }

        // The court's horses, alive on the obstacles' clock. Their model and coats are the carriage yard's, so only a court
        // at the yard's end has them.
        public static void Horses(Transform court, Layout layout, Component section)
        {
            if (layout.horses.Length == 0) return;
            var yard = section != null ? section.GetComponentInChildren<RoyalCarriageYard>(true) : null;
            if (yard == null) return;
            var root = Group(court, "Horses");
            foreach (var horse in layout.horses)
            {
                if (horse == null) continue;
                var stall = Group(root, "Stall", V(horse.at));
                stall.localRotation = Quaternion.Euler(0f, horse.yaw, 0f);
                stall.gameObject.AddComponent<MewsHorse>().Configure((YardHorse.Coat)(horse.coat % 3), horse.seed);
            }
            yard.DressHorses(root);
        }

        // The section's own people, standing in its court (pictures: they take nobody's way).
        public static void People(Transform court, Layout layout)
        {
            if (layout.people.Length == 0) return;
            var root = Group(court, "People");
            foreach (var person in layout.people)
            {
                if (person == null) continue;
                var model = Resources.Load<GameObject>(person.model);
                if (model == null)
                {
                    Debug.LogWarning("[구간 끝 공간] 모델을 불러오지 못했습니다: Resources/" + person.model + ".fbx");
                    continue;
                }
                var post = Group(root, model.name, V(person.at));
                post.localRotation = Quaternion.Euler(0f, person.yaw, 0f);
                var go = UnityEngine.Object.Instantiate(model, post, false);
                go.name = model.name;
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(c);
                var renderers = go.GetComponentsInChildren<Renderer>(true);
                var skin = Skin(person.skin);
                if (skin != null)
                    foreach (var r in renderers)
                    {
                        var materials = r.sharedMaterials;
                        for (int i = 0; i < materials.Length; i++) materials[i] = skin;
                        r.sharedMaterials = materials;
                    }
                if (!string.IsNullOrEmpty(person.clip)) FlagDrillYardDressing.Play(go, person.clip, person.time);
                var group = post.gameObject.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(.02f, renderers) });
                group.RecalculateBounds();
            }
        }

        // ------------------------------------------------------------------------------------------- small things
        public static Transform Group(Transform parent, string name, Vector3 at = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        public static Vector3 V(float[] v) => v != null && v.Length >= 3 ? new Vector3(v[0], v[1], v[2]) : Vector3.zero;

        static Vector3 Scale(float[] v) => v == null || v.Length == 0 ? Vector3.one : v.Length < 3 ? Vector3.one * v[0] : new Vector3(v[0], v[1], v[2]);
    }
}
