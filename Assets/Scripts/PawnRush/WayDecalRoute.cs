using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The way's gold chevrons on the maps that have no *WayDecals of their own (2026-12-22, the user: "나머지 맵도 데칼이 없는 곳
    // 해주고"): the same flow and the same box as everywhere (WayDecalFlow, WayDecalBox), along lines baked from the map
    // itself. The bake (WayLineBake in the editor assembly, Tools/Run-WayDecals.ps1 -Bake) follows the section's
    // ProgressPath over the floor that is drawn there and keeps only what stands still: no line over a gap, a ladder, a
    // moving platform or through a wall.
    //   Resources/WayDecals/<section id>.txt: a line of the way each, "step | x,y,z x,y,z ..." in the section's frame
    //   (m; the step: how high its stairs' treads stand, 0 none), "#" a comment.
    // A section without a file has no chevrons of this kind. Pictures only: nothing of the course changes.
    public sealed class WayDecalRoute : MonoBehaviour
    {
        public const string Folder = "WayDecals/", MarkName = "Route way chevron (decal)";
        const float Size = 1.05f, DrawDistance = 28f;
        static readonly Color Gold = new Color(1f, .5f, .04f);
        // the builders' bar arrows on these maps: not drawn once the chevrons lie there
        static readonly string[] Bars = { "RR arrow", "BH arrow", "AL arrow", "KC arrow", "JW chevron", "BH way arrow" };

        static Material material;
        WayDecalFlow flow;
        int frames;

        /// <summary>Called by the section as it starts.</summary>
        public static void Lay(PawnRushSection section)
        {
#if CF_URP
            if (section == null || section.GetComponent<WayDecalRoute>() != null) return;
            var baked = Resources.Load<TextAsset>(Folder + section.Id);
            if (baked == null) return;
            var gold = GoldMaterial();
            if (gold == null) return;
            var route = section.gameObject.AddComponent<WayDecalRoute>();
            route.flow = new WayDecalFlow(section.transform, gold, MarkName, Size, DrawDistance);
            foreach (var (line, step) in Read(baked.text)) route.flow.Add(line, step);
            route.flow.Tick(Time.time);
#endif
        }

        public static List<(Vector3[] line, float step)> Read(string text)
        {
            var lines = new List<(Vector3[], float)>();
            foreach (var raw in text.Split('\n'))
            {
                string row = raw.Trim();
                int bar = row.IndexOf('|');
                if (row.Length == 0 || row[0] == '#' || bar < 0) continue;
                var points = new List<Vector3>();
                foreach (var word in row.Substring(bar + 1).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
                {
                    var n = word.Split(',');
                    if (n.Length == 3) points.Add(new Vector3(Number(n[0]), Number(n[1]), Number(n[2])));
                }
                if (points.Count > 1) lines.Add((points.ToArray(), Number(row.Substring(0, bar))));
            }
            return lines;
        }

        static float Number(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

        void Update()
        {
            flow?.Tick(Time.time);
            // The dressings come over the first frames.
            if (frames < 120 && (++frames == 5 || frames == 120)) HideBars();
        }

        void HideBars()
        {
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
                if (System.Array.IndexOf(Bars, r.name) >= 0) r.forceRenderingOff = true;
        }

        // The gallery's decal material with the banquet hall's chevron painted gold, as the maps' own *WayDecals have it: the
        // chevron's shape is its alpha times its brightness, so the emission is gold there and nothing elsewhere.
        static Material GoldMaterial()
        {
            if (material != null) return material;
            var source = Resources.Load<Material>("PortraitGallery/Fx/PG Glow Decal");
            var chevron = Resources.Load<Texture2D>("PawnRushMiniGames/Fx/T_Turn_Chevron");
            if (source == null || chevron == null)
            {
                Debug.LogWarning("[길 안내 데칼] 데칼 재질 또는 갈매기표가 없습니다");
                return null;
            }
            int w = chevron.width, h = chevron.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var was = RenderTexture.active;
            Graphics.Blit(chevron, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = "Way chevron (gold)", wrapMode = TextureWrapMode.Clamp };
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            var px = t.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                px[i] = new Color(Gold.r, Gold.g, Gold.b, c.a / 255f * Mathf.Max(c.r, Mathf.Max(c.g, c.b)) / 255f);
            }
            t.SetPixels32(px);
            t.Apply(true, true);
            material = new Material(source) { name = "Way chevron" };
            material.SetTexture("Base_Map", t);
            return material;
        }
    }
}
