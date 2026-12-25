using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    public static partial class Course01v4Builder
    {
        const string RegaliaName = "Hall regalia (R1191)";
        static readonly System.Collections.Generic.Dictionary<StairHallVault.Kind, Material> regalia =
            new System.Collections.Generic.Dictionary<StairHallVault.Kind, Material>();

        // What the hall wears for the reception, in the colours it already has (the balcony's velvet and ebony, the hub
        // chandelier's crystal and candles).
        static Material RegaliaMaterial(StairHallVault.Kind kind)
        {
            if (regalia.TryGetValue(kind, out var m) && m != null) return m;
            switch (kind)
            {
                case StairHallVault.Kind.Porphyry: m = PieceFigure.Lit(new Color(.33f, .035f, .06f), .62f); break;
                case StairHallVault.Kind.Black: m = PieceFigure.Lit(new Color(.055f, .05f, .06f), .8f); break;
                case StairHallVault.Kind.Velvet: m = PieceFigure.Lit(new Color(.46f, .03f, .07f), .22f); break;
                case StairHallVault.Kind.Leaf: m = PieceFigure.Lit(new Color(.12f, .24f, .09f), .3f); break;
                case StairHallVault.Kind.Rose: m = PieceFigure.Lit(new Color(.68f, .03f, .07f), .3f); break;
                case StairHallVault.Kind.Blush: m = PieceFigure.Lit(new Color(.96f, .82f, .76f), .3f); break;
                case StairHallVault.Kind.Wax: m = PieceFigure.Lit(new Color(.96f, .93f, .86f), .3f); break;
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
            return regalia[kind] = m;
        }

        // The same looks for what is drawn elsewhere (RopeRail).
        public static Material RegaliaLook(StairHallVault.Kind kind) => CeilingMaterial(kind);

        public static void GrandStairHallRegalia(GrandStairHall hall)
        {
            var content = hall != null ? hall.transform.Find(GrandStairHall.ContentName) : null;
            if (content == null || content.Find(RegaliaName) != null) return;
            var root = new GameObject(RegaliaName).transform;
            root.SetParent(content, false);
            int triangles = 0;
            foreach (var part in StairHallRegalia.Spiral()) triangles += Lay(root, part, false, true).triangles.Length / 3;
            triangles += StoneColumns(content);
            foreach (var part in StairHallRegalia.DaisInlay()) triangles += Lay(root, part, false, false).triangles.Length / 3;
            foreach (var part in StairHallRegalia.Bridge())
            {
                triangles += Lay(root, part, false, true).triangles.Length / 3;
                if (part.Name == StairHallRegalia.BridgeChains) root.GetChild(root.childCount - 1).GetComponent<Renderer>().sharedMaterial = RopeRail.Look(part.Kind);
            }
            Panes(content);
            foreach (var rail in StairHallRegalia.Rails()) triangles += RopeRail.Lay(root, rail);
            Debug.Log("[대계단 홀] 손님맞이 단장: 조각 " + root.childCount + "개, 삼각형 " + triangles + "개");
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

        // The glass stones cut like crystal: the same box, the same glass, another mesh (GuessBridge shows and hides it).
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
            }
        }
    }
}
