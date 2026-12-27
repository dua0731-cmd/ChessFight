using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1211: what the scan's heights come to for the eye. In each section, on up to Spots places where something without a
    // collider is drawn over the walked floor, a round mark is laid as the skills lay theirs (2 cm over the collider, Skill
    // Flat) and seen from the game camera's distance: as before R1211, as now, and - what it should look like - lifted by hand
    // onto what covers the floor. marks_maps.txt: how much of that is seen before and now; try_<id>.jpg: before | now, twice
    // a row, the places in marks_maps.txt's order.
    static class SkillFloorTry
    {
        const int Spots = 12, W = 480, H = 270;
        const float Least = .015f, Most = .2f, Block = 1.5f, Apart = 6f, Across = 2.4f;

        struct Spot { public Vector3 floor; public float over; public string who; }
        sealed class Cell { public int n; public float sum; public Dictionary<string, int> who = new Dictionary<string, int>(); public List<Spot> some = new List<Spot>(); }

        static readonly Dictionary<Vector3Int, Cell> cells = new Dictionary<Vector3Int, Cell>();
        static Material mat;

        public static void Clear() => cells.Clear();

        public static void Note(Vector3 floor, float over, string who)
        {
            if (over < Least || over > Most) return;
            var key = Vector3Int.FloorToInt(floor / Block);
            if (!cells.TryGetValue(key, out var c)) cells[key] = c = new Cell();
            c.n++;
            c.sum += over;
            c.who.TryGetValue(who, out int k);
            c.who[who] = k + 1;
            if (c.n % 8 == 1) c.some.Add(new Spot { floor = floor, over = over, who = who });
        }

        static List<Spot> Pick()
        {
            // The best covered block of each thing first, then the next best ones, never two within Apart of each other.
            var picked = new List<Spot>();
            var named = new HashSet<string>();
            var blocks = cells.Values.Where(c => c.n >= 60).OrderByDescending(c => c.n).ToList();
            for (int round = 0; round < 2 && picked.Count < Spots; round++)
                foreach (var c in blocks)
                {
                    if (picked.Count >= Spots) break;
                    string who = c.who.OrderByDescending(x => x.Value).First().Key;
                    if (round == 0 && named.Contains(who)) continue;
                    float mean = c.sum / c.n;
                    var s = c.some.Where(x => x.who == who).OrderBy(x => Mathf.Abs(x.over - mean)).FirstOrDefault();
                    if (s.who == null || picked.Any(p => (p.floor - s.floor).sqrMagnitude < Apart * Apart)) continue;
                    picked.Add(s);
                    named.Add(who);
                }
            return picked;
        }

        static Material Mark()
        {
            if (mat != null) return mat;
            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float r = new Vector2((x + .5f) / N * 2f - 1f, (y + .5f) / N * 2f - 1f).magnitude;
                    float a = r > .98f ? 0f : r > .82f ? .95f : .4f;
                    px[y * N + x] = new Color(.1f, .85f, 1f, a);
                }
            tex.SetPixels32(px);
            tex.Apply(true);
            var shader = Shader.Find("ChessFight/Skill Flat");
            if (shader == null) shader = Resources.Load<Shader>("PawnRushSkillFx/SkillFlat");
            mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, mainTexture = tex };
            return mat;
        }

        public static string Run(string id, string folder)
        {
            var spots = Pick();
            if (spots.Count == 0) return id + "  no covered floor to try";
            var mark = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(mark.GetComponent<Collider>());
            var mr = mark.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Mark();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mark.transform.localScale = Vector3.one * Across;
            var eye = new GameObject("Skill floor eye").AddComponent<Camera>();
            eye.fieldOfView = 60f;
            eye.nearClipPlane = .1f;
            eye.farClipPlane = 300f;
            GameObject sun = null;
            if (!Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Any(l => l.type == LightType.Directional && l.isActiveAndEnabled))
            {
                sun = new GameObject("Skill floor sun");
                var l = sun.AddComponent<Light>();
                l.type = LightType.Directional;
                sun.transform.rotation = Quaternion.Euler(50f, 30f, 0f);
            }
            var rt = new RenderTexture(W, H, 24);
            var read = new Texture2D(W, H, TextureFormat.RGB24, false);
            int rows = (spots.Count + 1) / 2;
            var sheet = new Texture2D(W * 4, H * rows, TextureFormat.RGB24, false);
            var lines = new List<string>();
            float before = 0f, now = 0f, worst = 2f;
            int tried = 0;
            Color32[] Shot(bool shown, float lift)
            {
                mr.enabled = shown;
                Shader.SetGlobalFloat("_SkillFloorLift", lift);
                eye.targetTexture = rt;
                eye.Render();
                RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                RenderTexture.active = null;
                return read.GetPixels32();
            }
            try
            {
                foreach (var s in spots)
                {
                    // From 3.4 m back and 2 m up, whichever way round nothing solid stands between.
                    bool open = false;
                    for (int k = 0; k < 12 && !open; k++)
                    {
                        Vector3 at = s.floor + Quaternion.Euler(0f, k * 30f, 0f) * new Vector3(0f, 2f, -3.4f);
                        if (Physics.Linecast(s.floor + Vector3.up * .3f, at, ~0, QueryTriggerInteraction.Ignore) || Physics.CheckSphere(at, .25f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        eye.transform.SetPositionAndRotation(at, Quaternion.LookRotation(s.floor + Vector3.up * .3f - at));
                        open = true;
                    }
                    if (!open) continue;
                    Vector3 up = Physics.Raycast(s.floor + Vector3.up * .2f, Vector3.down, out var hit, .5f, ~0, QueryTriggerInteraction.Ignore) ? hit.normal : Vector3.up;
                    mark.transform.SetPositionAndRotation(s.floor + up * .02f, Quaternion.LookRotation(-up, Mathf.Abs(up.y) > .99f ? Vector3.forward : Vector3.up));
                    var bare = Shot(false, 0f);
                    var old = Shot(true, -1f);
                    var fresh = Shot(true, 0f);
                    mark.transform.position = s.floor + up * (s.over + .03f);
                    var whole = Shot(true, -1f);
                    int all = Changed(bare, whole);
                    if (all < 400) continue;   // (something drawn without a collider stands in the way of the eye)
                    float a = Changed(bare, old) / (float)all, b = Changed(bare, fresh) / (float)all;
                    int col = tried % 2 * 2, row = rows - 1 - tried / 2;
                    sheet.SetPixels32(col * W, row * H, W, H, old);
                    sheet.SetPixels32((col + 1) * W, row * H, W, H, fresh);
                    tried++;
                    before += a;
                    now += b;
                    worst = Mathf.Min(worst, b);
                    Vector3 local = s.floor;
                    lines.Add($"    {tried,2}  {a * 100f,4:0}% -> {b * 100f,4:0}%   {s.over * 100f,4:0.0} cm  {s.who}  at {local.x:0.0},{local.y:0.00},{local.z:0.0}");
                }
                if (tried > 0)
                {
                    sheet.Apply();
                    File.WriteAllBytes(Path.Combine(folder, "try_" + id + ".jpg"), sheet.EncodeToJPG(85));
                }
            }
            finally
            {
                Shader.SetGlobalFloat("_SkillFloorLift", 0f);
                eye.targetTexture = null;
                Object.DestroyImmediate(mark);
                Object.DestroyImmediate(eye.gameObject);
                if (sun != null) Object.DestroyImmediate(sun);
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(read);
                Object.DestroyImmediate(sheet);
            }
            if (tried == 0) return id + "  no covered floor the eye reaches";
            return $"{id}  {tried} places: the mark is seen {before / tried * 100f:0}% before, {now / tried * 100f:0}% now (least {worst * 100f:0}%)\n" + string.Join("\n", lines);
        }

        static int Changed(Color32[] a, Color32[] b)
        {
            int n = 0;
            for (int i = 0; i < a.Length; i++)
                if (Mathf.Abs(a[i].r - b[i].r) >= 14 || Mathf.Abs(a[i].g - b[i].g) >= 14 || Mathf.Abs(a[i].b - b[i].b) >= 14) n++;
            return n;
        }
    }
}
