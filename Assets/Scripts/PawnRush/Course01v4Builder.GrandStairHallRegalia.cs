using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    public static partial class Course01v4Builder
    {
        internal const string RegaliaName = "Hall regalia (R1191)";
        static readonly System.Collections.Generic.Dictionary<StairHallVault.Kind, Material> regalia =
            new System.Collections.Generic.Dictionary<StairHallVault.Kind, Material>();

        // What the hall wears for the reception, in the colours it already has (the balcony's velvet and ebony, the hub
        // chandelier's crystal and candles).
        static Material RegaliaMaterial(StairHallVault.Kind kind)
        {
            if (regalia.TryGetValue(kind, out var m) && m != null) return m;
            switch (kind)
            {
                case StairHallVault.Kind.Black: m = HallBlackMarble(); break;
                case StairHallVault.Kind.Brass: m = HallBrass(); break;
                // The dark colours keep a little of their own light: most of the hall lies in the shade of its walls, where the
                // roses, their leaves and the red panels came out black, the candles grey.
                case StairHallVault.Kind.Porphyry: m = Glowing(new Color(.36f, .04f, .065f), .5f, new Color(.022f, .0018f, .0036f)); break;
                case StairHallVault.Kind.Velvet: m = Glowing(new Color(.52f, .035f, .07f), .1f, new Color(.03f, .002f, .004f)); break;
                case StairHallVault.Kind.Leaf: m = Glowing(new Color(.20f, .36f, .13f), .12f, new Color(.010f, .024f, .006f)); break;
                case StairHallVault.Kind.Hedge: m = Glowing(new Color(.085f, .17f, .065f), .05f, new Color(.0025f, .0065f, .0015f)); break;
                case StairHallVault.Kind.Rose: m = Glowing(new Color(.74f, .035f, .08f), .12f, new Color(.075f, .003f, .008f)); break;
                case StairHallVault.Kind.Blush: m = Glowing(new Color(.97f, .82f, .76f), .12f, new Color(.075f, .052f, .044f)); break;
                case StairHallVault.Kind.Wax: m = Glowing(new Color(.97f, .92f, .80f), .2f, new Color(.42f, .31f, .17f)); break;   // lit by its flame
                case StairHallVault.Kind.Flame:
                    // the hub chandelier's candle light, turned down: these burn a metre from the runners
                    m = LitMaterials.NewLit(new Color(1f, .9f, .64f), .6f);
                    LitMaterials.SetEmission(m, CandleLight * 4f);
                    break;
                case StairHallVault.Kind.Lustre:
                    // the hub chandelier's crystal, less lit from within, so that near its facets show
                    m = LitMaterials.NewLit(new Color(.80f, .90f, 1f), .97f, .35f);
                    LitMaterials.SetEmission(m, new Color(.62f, .76f, .95f) * .5f);
                    break;
                case StairHallVault.Kind.Globe: m = StairMaterial("Stair_Glass"); break;
                case StairHallVault.Kind.Floor: m = HallMarble(); break;
                default: m = PalaceMaterial("Palace_Stone"); break;
            }
            // the hall picture knows its candles and its crystal by these names (GrandStairHallPicture.Retouched)
            if (kind == StairHallVault.Kind.Wax || kind == StairHallVault.Kind.Flame || kind == StairHallVault.Kind.Lustre) m.name = "Hall regalia " + kind;
            return regalia[kind] = m;
        }

        // A solid colour with a little light of its own (a linear colour, as the shader takes it).
        internal static Material Glowing(Color color, float smooth, Color own)
        {
            var m = LitMaterials.NewLit(color, smooth);
            LitMaterials.SetEmission(m, own);
            return m;
        }

        // The crystal bridge's chains: gold, in the transparent queue though they are solid. The hidden pawn's silhouette
        // (CameraSilhouette, queue 2990) would paint a blue dash on every link that crosses the pawn.
        internal const string ChainLook = "Crystal bridge chain gold";
        static Material chainGold;

        static Material ChainMaterial()
        {
            if (chainGold == null) chainGold = new Material(CeilingMaterial(StairHallVault.Kind.Gold)) { name = ChainLook, renderQueue = (int)RenderQueue.Transparent };
            return chainGold;
        }

        public static void GrandStairHallRegalia(GrandStairHall hall)
        {
            var content = hall != null ? hall.transform.Find(GrandStairHall.ContentName) : null;
            if (content == null || content.Find(RegaliaName) != null) return;
            OldHandRail(hall, content);
            var root = new GameObject(RegaliaName).transform;
            root.SetParent(content, false);
            int triangles = 0;
            foreach (var part in StairHallRegalia.Spiral()) triangles += Lay(root, part, false, true).triangles.Length / 3;
            triangles += StoneColumns(content);
            foreach (var part in StairHallRegalia.DaisInlay()) triangles += Lay(root, part, false, false).triangles.Length / 3;
            foreach (var part in StairHallRegalia.Bridge())
            {
                triangles += Lay(root, part, false, true).triangles.Length / 3;
                if (part.Name == StairHallRegalia.BridgeChains) root.GetChild(root.childCount - 1).GetComponent<Renderer>().sharedMaterial = ChainMaterial();
            }
            Panes(content);
            Debug.Log("[대계단 홀] 손님맞이 단장: 조각 " + root.childCount + "개, 삼각형 " + triangles + "개");
        }

        // The landing's old wooden railing is out of the hall's model (R823) but for two slivers of its hand rail, 18 m long:
        // they hung in the air along the landing's north edge. They are part of one mesh with the hall's other railings, which
        // a build cannot read, so its wood leaves them out (PR_WorldWood).
        static void OldHandRail(GrandStairHall hall, Transform content)
        {
            int found = 0;
            foreach (var r in hall.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name != "HallV15_Balustrades") continue;
                Vector3 a = r.transform.InverseTransformPoint(content.TransformPoint(new Vector3(-14.2f, 8.88f, 66f)));
                Vector3 b = r.transform.InverseTransformPoint(content.TransformPoint(new Vector3(4.2f, 9.08f, 66.12f)));
                var slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] == null || !slots[i].HasProperty("_GoneHalf")) continue;
                    slots[i] = new Material(slots[i]) { name = slots[i].name + " (without the landing's)" };
                    slots[i].SetVector("_GoneAt", (a + b) * .5f);
                    slots[i].SetVector("_GoneHalf", new Vector3(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y), Mathf.Abs(b.z - a.z)) * .5f);
                    found++;
                }
                r.sharedMaterials = slots;
            }
            if (found == 0) Debug.LogError("[대계단 홀] 층계참의 옛 난간(HallV15_Balustrades의 나무)을 찾지 못했습니다");
        }

        // The same thing drawn fine up to `nearFor` metres from its middle and plain beyond.
        static int TwoLevels(Transform parent, string name, System.Func<bool, System.Collections.Generic.List<StairHallVault.Part>> parts, float nearFor)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            int triangles = 0;
            var levels = new LOD[2];
            var size = Vector3.zero;
            for (int i = 0; i < 2; i++)
            {
                var level = new GameObject(i == 0 ? "Near" : "Far").transform;
                level.SetParent(root, false);
                foreach (var part in parts(i == 0)) triangles += Lay(level, part, false, true).triangles.Length / 3;
                var drawn = level.GetComponentsInChildren<Renderer>(true);
                var box = drawn[0].bounds;
                foreach (var r in drawn) box.Encapsulate(r.bounds);
                if (i == 0) size = box.size;
                levels[i] = new LOD(0f, drawn);
            }
            levels[0].screenRelativeTransitionHeight = Mathf.Clamp(Mathf.Max(size.x, Mathf.Max(size.y, size.z)) * .866f / nearFor, .01f, .95f);
            var group = root.gameObject.AddComponent<LODGroup>();
            group.SetLODs(levels);
            group.RecalculateBounds();
            return triangles;
        }

        // The floating stones on columns of their own: on the stone itself, so a bobbing one goes up and down with it (and
        // sinks with it when a piece lands, FloatingPadFx).
        internal const string StoneColumnName = "Pad column (R1191)";

        static int StoneColumns(Transform content)
        {
            GameObject first = null;
            int triangles = 0;
            foreach (var stone in content.GetComponentsInChildren<Transform>(true))
            {
                if (!stone.name.StartsWith("Floating stone ") || stone.Find("Pad model") == null || stone.Find(StoneColumnName) != null) continue;
                GameObject column;
                if (first == null)
                {
                    column = first = new GameObject(StoneColumnName);
                    column.transform.SetParent(stone, false);
                    foreach (var part in StairHallRegalia.StoneColumnParts()) triangles += Lay(column.transform, part, false, true).triangles.Length / 3;
                }
                else
                {
                    column = Object.Instantiate(first, stone, false);
                    column.name = StoneColumnName;
                }
                var s = stone.localScale;
                column.transform.localPosition = Vector3.up;   // the stone's top, as its model's
                column.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            }
            return triangles * 8;
        }

        // The glass stones cut like crystal: the same box, the same glass, another mesh (GuessBridge shows and hides it), and
        // what their frames show once the glass is gone.
        static void Panes(Transform content)
        {
            var bridge = content.GetComponentInChildren<GuessBridge>(true);
            if (bridge == null) return;
            var part = StairHallRegalia.Pane();
            Mesh cut = null;
            for (int i = 0; i < bridge.Rows * 2; i++)
            {
                var square = i < bridge.Rows ? bridge.LeftAt(i) : bridge.RightAt(i - bridge.Rows);
                if (square == null || !square.TryGetComponent<MeshFilter>(out var filter)) continue;
                var size = square.transform.localScale;
                if (cut == null)
                {
                    // in the box's own frame: a unit cube under its scale
                    var points = new Vector3[part.Points.Count];
                    var normals = new Vector3[points.Length];
                    for (int k = 0; k < points.Length; k++)
                    {
                        var p = part.Points[k];
                        var n = part.Normals[k];
                        points[k] = new Vector3((float)p.X / size.x, (float)p.Y / size.y, (float)p.Z / size.z);
                        normals[k] = new Vector3((float)n.X * size.x, (float)n.Y * size.y, (float)n.Z * size.z).normalized;
                    }
                    cut = new Mesh { name = part.Name, vertices = points, normals = normals, triangles = part.Triangles.ToArray() };
                    cut.RecalculateBounds();
                }
                filter.sharedMesh = cut;
                if (square.transform.Find(GuessBridge.EmptyFrame) != null) continue;
                var frame = new GameObject(GuessBridge.EmptyFrame).transform;
                frame.SetParent(square.transform, false);
                frame.localScale = new Vector3(1f / size.x, 1f / size.y, 1f / size.z);
                Lay(frame, StairHallRegalia.EmptyFrame(), false, false);
                frame.GetComponentInChildren<Renderer>().sharedMaterial = ChainMaterial();
                frame.gameObject.SetActive(false);
            }
        }
    }
}
