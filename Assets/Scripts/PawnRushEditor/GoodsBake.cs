using System;
using System.Collections.Generic;
using System.IO;
using ChessFight.Game;
using ChessFight.Network;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1135: photographs what 꾸미기 has, and the six pieces of both teams, for their cards (Game/GoodsPictures) into
    // Assets/Resources/Menu/Goods. The models, the emotes and their effects are the game's own (CourtTheatre); each is stood up far
    // below the scene in three lamps of its own. Two shots of each, on black and on white: what differs between them is what shows
    // through, so glows, smoke and edges melt into any card. While the game plays: ChessFight > Lobby > 꾸미기 카드 그림 찍기.
    public static class GoodsBake
    {
        public const string Into = "Assets/Resources/" + GoodsPictures.Folder;
        const int Wide = 512, High = 288, Square = 256, Fine = 3;
        const float Below = -1400f, Lens = 24f;
        static readonly Vector3 Front = Vector3.back;   // the way things face, towards the camera

        // An emote's picture: the moment (share of its length), the actor turned (degrees), how much of the card's height it fills,
        // and the middle of the card against the actor's middle (shares of its height).
        struct Pose { public float At, Turn, Fill, X, Y; }
        static Pose P(float at, float turn = 0f, float fill = .84f, float x = 0f, float y = 0f) => new Pose { At = at, Turn = turn, Fill = fill, X = x, Y = y };
        const float Step = 1f / 30f;   // an emote is played on from its start: its stars, notes and floors come with time
        // By CourtInventory.Index: the pawn's five, the rook's, the knight's, the bishop's, the queen's.
        static readonly Pose[] Moments =
        {
            // 한 칸 행진: saluting, crowned; 주먹 불끈: its star; 깡충깡충 춤: both arms up; 눈 가리고 숨기; 땅 치며 울상: fountains of tears
            P(.78f, 0f, .78f, 0f, .05f), P(.22f, 0f, .68f, .04f, .1f), P(.94f, 0f, .76f, 0f, .02f), P(.21f, 0f, .76f, 0f, .03f), P(.54f, 0f, .66f, 0f, .06f),
            // 직선 쿵쿵: the last thump; 철벽 자랑: walls, torches, gate and flag; 성벽 축제: lit; 와르르: bursting apart; 전면 포격: the big gun
            P(.86f, 0f, .74f, 0f, -.03f), P(.54f, 0f, .62f, 0f, .18f), P(.46f, 0f, .7f, 0f, .08f), P(.54f, 0f, .78f), P(.62f, 0f, .6f, 0f, .2f),
            // ㄱ자 뜀: in the air; 한 판 붙자: helmet and target; 말발굽 탭댄스; 짚더미로 쏙: peeping at the carrot; 불타는 질주: through the fence
            P(.46f, 0f, .76f, 0f, -.1f), P(.38f, 0f, .74f, .22f, .06f), P(.54f, 0f, .76f, 0f, -.06f), P(.7f, 0f, .8f, -.12f, 0f), P(.46f, 0f, .68f, 0f, .08f),
            // 대각선 미끄러짐; 한 수 아래: its halo gone red; 종소리 지그재그; 들통: everything it had hidden; 벼락
            P(.86f, 0f, .8f, 0f, -.05f), P(.62f, 0f, .7f, .12f, .12f), P(.86f, 0f, .7f, 0f, .06f), P(.62f, 0f, .8f), P(.62f, 0f, .6f, 0f, .24f),
            // 사방 회전: a wink; 부채 너머로; 여왕의 왈츠: ribbons and hearts; 잠시 실례: out from behind the screen; 여왕의 진노: her roses
            P(.86f, 0f, .76f, 0f, -.04f), P(.3f, 0f, .72f, 0f, .08f), P(.86f, 0f, .62f, 0f, .2f), P(.7f, 0f, .76f, 0f, .06f), P(.66f, 0f, .75f, 0f, .03f),
        };

        static readonly Queue<Action> work = new Queue<Action>();
        static readonly List<string> written = new List<string>();
        public static string State => work.Count + " left, " + written.Count + " written";

        [MenuItem("ChessFight/Lobby/꾸미기 카드 그림 찍기")]
        static void Menu() => Debug.Log(All(""));

        /// <summary>Takes the pictures whose file names have one of the words (parted by commas), "" for all, one a tick.</summary>
        public static string All(string only)
        {
            if (!Application.isPlaying || CourtTheatre.Create == null) return "Play first: the goods are made as the game makes them";
            work.Clear();
            written.Clear();
            var words = only.Split(',');
            bool Wanted(string file) => only.Length == 0 || Array.Exists(words, w => file == w || (w.EndsWith("*") && file.StartsWith(w.TrimEnd('*'))));
            for (int i = 0; i < CourtInventory.Count; i++)
            {
                int item = i, kind = CourtInventory.Kind(i);
                if (kind < 0 || kind == CourtInventory.Spray || !Wanted(GoodsPictures.FileOf(i))) continue;
                work.Enqueue(() => Write(GoodsPictures.FileOf(item), Good(item)));
            }
            foreach (PieceKind kind in Enum.GetValues(typeof(PieceKind)))
                for (int t = 0; t < 2; t++)
                {
                    var piece = kind; int team = t;
                    if (Wanted(GoodsPictures.FileOf(piece, team))) work.Enqueue(() => Write(GoodsPictures.FileOf(piece, team), Piece(piece, team)));
                }
            Directory.CreateDirectory(Into);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            return work.Count + " to take";
        }

        static void Tick()
        {
            if (work.Count > 0 && Application.isPlaying)
            {
                try { work.Dequeue()(); }
                catch (Exception e) { Debug.LogException(e); }
                return;
            }
            EditorApplication.update -= Tick;
            work.Clear();
            foreach (string path in written) Import(path);
            Debug.Log("[GoodsBake] " + written.Count + " pictures in " + Into);
        }

        static void Write(string file, Texture2D picture)
        {
            string path = Into + file + ".png";
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Object.Destroy(picture);
            written.Add(path);
        }

        static void Import(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) return;
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 512;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        // ---------- one picture ----------

        static Texture2D Good(int item)
        {
            using (var set = new Studio(false))
            {
                var good = CourtTheatre.Create(item, set.Root, set.Root.position, Front);
                try
                {
                    var eye = set.Eye.transform;
                    int kind = CourtInventory.Kind(item);
                    if (kind == CourtInventory.Emote)
                    {
                        var pose = Moments[CourtInventory.Index(item)];
                        good.Root.rotation *= Quaternion.Euler(0f, pose.Turn, 0f);
                        var middle = set.Root.position + Vector3.up * good.Tall * .5f;
                        eye.position = middle + new Vector3(0f, good.Tall * .3f, -good.Tall * 7f);
                        eye.LookAt(middle);
                        for (float t = 0f; t < pose.At * good.Length; t += Step) good.Pose(t, set.Eye);
                        good.Pose(pose.At * good.Length, set.Eye);
                        var body = set.Seen(Actor(good.Root));
                        float high = body.height / pose.Fill;
                        set.Frame(new Vector2(body.center.x + pose.X * body.height * High / Wide, body.center.y + pose.Y * body.height), high);
                        good.Pose(pose.At * good.Length, set.Eye);
                        return set.Shoot(Wide, High, set.Ground(set.Root.position, good.Tall * .3f, good.Tall * .3f));
                    }
                    bool blade = kind == CourtInventory.Blade;
                    good.Root.localRotation = blade ? Quaternion.Euler(0f, 0f, -60f) * Quaternion.Euler(0f, 24f, 0f)
                        : Quaternion.LookRotation(Front) * Quaternion.Euler(0f, item == 8 ? -38f : 38f, 0f);
                    var box = Extent(good.Root);
                    eye.position = box.center + (blade ? Front : new Vector3(0f, .28f, -1f).normalized) * (box.extents.magnitude * 6f);
                    eye.LookAt(box.center);
                    var seen = set.Seen(null);
                    float need = Mathf.Max(seen.height, seen.width) * (blade ? 1.08f : 1.16f);
                    set.Frame(seen.center + (blade ? Vector2.zero : new Vector2(0f, -seen.height * .02f)), need);
                    return set.Shoot(Wide, High, blade ? null : set.Ground(new Vector3(box.center.x, box.min.y, box.center.z), box.extents.x * .92f, box.extents.z * .92f));
                }
                finally { good.Dispose(); }
            }
        }

        static Texture2D Piece(PieceKind kind, int team)
        {
            using (var set = new Studio(team == 1))
            {
                var figure = MenuArt.Figure(set.Root, kind, team, Vector3.zero, Front + Vector3.right * .22f, 1f);
                figure.Pose(new FigurePose { ArmLeft = -.5f, ArmRight = -.5f });
                GameCharacters.Round(figure.Root);   // its near shape, as in the codex
                var box = Extent(figure.Root.transform);
                var eye = set.Eye.transform;
                set.Eye.aspect = 1f;
                eye.position = box.center + new Vector3(0f, .1f, -1f).normalized * (box.extents.magnitude * 6f);
                eye.LookAt(box.center);
                var seen = set.Seen(null);
                set.Frame(seen.center, Mathf.Max(seen.height, seen.width) * 1.04f);
                return set.Shoot(Square, Square, null);
            }
        }

        // An emote's actor without its things and effects: the biggest skinned figure.
        static Renderer Actor(Transform root)
        {
            Renderer most = null;
            float tall = 0f;
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!r.enabled || r.sharedMesh == null || r.sharedMesh.vertexCount < tall) continue;
                most = r;
                tall = r.sharedMesh.vertexCount;
            }
            return most;
        }

        static Bounds Extent(Transform root)
        {
            var all = new Bounds(root.position, Vector3.zero);
            bool any = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                if (any) all.Encapsulate(r.bounds); else { all = r.bounds; any = true; }
            }
            return all;
        }

        // ---------- the studio ----------

        sealed class Studio : IDisposable
        {
            public readonly Transform Root;
            public readonly Camera Eye;
            readonly List<Light> dark = new List<Light>();
            readonly AmbientMode mode = RenderSettings.ambientMode;
            readonly Color sky = RenderSettings.ambientSkyColor, side = RenderSettings.ambientEquatorColor, ground = RenderSettings.ambientGroundColor;
            readonly SphericalHarmonicsL2 probe = RenderSettings.ambientProbe;
            readonly bool fog = RenderSettings.fog;
            Matrix4x4 lens;

            public Studio(bool black)
            {
                Root = new GameObject("Goods Studio").transform;
                Root.position = new Vector3(0f, Below, 0f);
                Eye = new GameObject("Goods Camera").AddComponent<Camera>();
                Eye.transform.SetParent(Root, false);
                Eye.enabled = false;
                Eye.clearFlags = CameraClearFlags.SolidColor;
                Eye.fieldOfView = Lens;
                Eye.nearClipPlane = .05f;
                Eye.farClipPlane = 60f;
                Eye.allowHDR = false;
                Eye.aspect = Wide / (float)High;
#if CF_URP
                Eye.GetUniversalAdditionalCameraData().renderPostProcessing = false;
#endif
                // the scene's own sun and fills reach everywhere: out for these pictures
                foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (light.enabled && light.type == LightType.Directional) { light.enabled = false; dark.Add(light); }
                Lamp(new Vector3(-3.4f, 5f, -5.4f), black ? 0xFFEFD8 : 0xFFF6EA, black ? 1.05f : .98f);
                Lamp(new Vector3(4f, 3f, 4f), 0xFFC98A, black ? 2.6f : 1.1f);
                Lamp(new Vector3(-4.5f, 2f, 3.5f), 0xFFE2B8, black ? 1.8f : .5f);
                Lamp(new Vector3(1f, -2f, -5f), 0xDCD6F0, black ? .15f : .12f);
                float even = black ? .7f : .8f;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = MenuArt.Hex(0xFFF0DD) * .5f * even;
                RenderSettings.ambientEquatorColor = MenuArt.Hex(0xE8D9C0) * .38f * even;
                RenderSettings.ambientGroundColor = MenuArt.Hex(0xE8D9C0) * .26f * even;
                RenderSettings.fog = false;
            }

            void Lamp(Vector3 from, int rgb, float power)
            {
                var light = new GameObject("Goods Light").AddComponent<Light>();
                light.transform.SetParent(Root, false);
                light.transform.rotation = Quaternion.LookRotation(-from.normalized);
                light.type = LightType.Directional;
                light.color = MenuArt.Hex(rgb);
                light.intensity = power;
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.ForcePixel;
            }

            // Where on the picture (0 to 1 each way, from the bottom left) anything is drawn, or `only` that renderer is.
            public Rect Seen(Renderer only)
            {
                var off = new List<Renderer>();
                if (only != null)
                    foreach (var r in Root.GetComponentsInChildren<Renderer>())
                        if (r != only && !r.forceRenderingOff) { r.forceRenderingOff = true; off.Add(r); }
                Eye.ResetProjectionMatrix();
                int w = Mathf.RoundToInt(256 * Eye.aspect), h = 256;
                var black = Take(w, h, Color.black);
                var white = Take(w, h, Color.white);
                foreach (var r in off) r.forceRenderingOff = false;
                int left = w, right = -1, low = h, top = -1;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        if (Through(black[y * w + x], white[y * w + x]) > .9f) continue;
                        left = Mathf.Min(left, x); right = Mathf.Max(right, x); low = Mathf.Min(low, y); top = Mathf.Max(top, y);
                    }
                if (right < 0) return new Rect(0f, 0f, 1f, 1f);
                return Rect.MinMaxRect(left / (float)w, low / (float)h, (right + 1f) / w, (top + 1f) / h);
            }

            // Looks at that part of the picture alone: its middle, and how much of the height (and as much of the width) it takes.
            public void Frame(Vector2 middle, float share)
            {
                Eye.ResetProjectionMatrix();
                lens = Eye.projectionMatrix;
                float zoom = 1f / Mathf.Max(.01f, share);
                Eye.projectionMatrix = Matrix4x4.Scale(new Vector3(zoom, zoom, 1f)) * Matrix4x4.Translate(new Vector3(1f - 2f * middle.x, 1f - 2f * middle.y, 0f)) * lens;
            }

            // A soft shadow under something that stands there, so wide and so deep: its middle and halves on the picture.
            public Rect? Ground(Vector3 at, float wide, float deep)
            {
                Vector2 On(Vector3 p) { var v = Eye.WorldToViewportPoint(p); return new Vector2(v.x, v.y); }
                Vector2 middle = On(at), sideways = On(at + Vector3.right * wide), back = On(at + Vector3.forward * deep);
                return new Rect(middle.x, middle.y, Mathf.Abs(sideways.x - middle.x) * 1.3f, Mathf.Abs(back.y - middle.y) * 1.3f);
            }

            public Texture2D Shoot(int wide, int high, Rect? shadow)
            {
                int w = wide * Fine, h = high * Fine;
                var black = Take(w, h, Color.black);
                var white = Take(w, h, Color.white);
                var picture = new Texture2D(wide, high, TextureFormat.RGBA32, true);
                var pixels = new Color[wide * high];
                for (int y = 0; y < high; y++)
                    for (int x = 0; x < wide; x++)
                    {
                        float r = 0f, g = 0f, b = 0f, a = 0f;
                        for (int j = 0; j < Fine; j++)
                            for (int i = 0; i < Fine; i++)
                            {
                                int at = (y * Fine + j) * w + x * Fine + i;
                                var on = black[at];
                                r += Mathf.Clamp01(on.r); g += Mathf.Clamp01(on.g); b += Mathf.Clamp01(on.b);
                                // what only adds light has no body of its own: as much as it is bright
                                a += Mathf.Max(1f - Through(on, white[at]), Mathf.Clamp01(Mathf.Max(on.r, Mathf.Max(on.g, on.b))));
                            }
                        float n = Fine * Fine;
                        r /= n; g /= n; b /= n; a = Mathf.Clamp01(a / n);
                        float under = 0f;
                        if (shadow is Rect s && s.width > 0f && s.height > 0f)
                        {
                            float dx = ((x + .5f) / wide - s.x) / s.width, dy = ((y + .5f) / high - s.y) / s.height;
                            float d = Mathf.Sqrt(dx * dx + dy * dy);
                            under = .5f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.35f, 1f, d)));
                        }
                        float whole = a + under * (1f - a);
                        var color = whole > .001f ? new Color(r / whole, g / whole, b / whole).gamma : Color.black;
                        color.a = whole;
                        pixels[y * wide + x] = color;
                    }
                picture.SetPixels(pixels);
                picture.Apply();
                return picture;
            }

            static float Through(Color black, Color white) => Mathf.Clamp01(((white.r - black.r) + (white.g - black.g) + (white.b - black.b)) / 3f);

            Color[] Take(int w, int h, Color back)
            {
                var into = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { antiAliasing = 4 };
                into.Create();
                var crop = Eye.projectionMatrix;
                Eye.backgroundColor = back;
                Eye.targetTexture = into;
                Eye.projectionMatrix = crop;
                Eye.Render();
                var was = RenderTexture.active;
                RenderTexture.active = into;
                var read = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true);
                read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                read.Apply();
                RenderTexture.active = was;
                Eye.targetTexture = null;
                into.Release();
                Object.Destroy(into);
                var pixels = read.GetPixels();
                Object.Destroy(read);
                return pixels;
            }

            public void Dispose()
            {
                foreach (var light in Root.GetComponentsInChildren<Light>()) light.enabled = false;
                foreach (var light in dark) if (light != null) light.enabled = true;
                RenderSettings.ambientMode = mode;
                RenderSettings.ambientSkyColor = sky;
                RenderSettings.ambientEquatorColor = side;
                RenderSettings.ambientGroundColor = ground;
                ZoneLight.PutBackAmbient(probe);
                RenderSettings.fog = fog;
                Root.gameObject.SetActive(false);
                Object.Destroy(Root.gameObject);
            }
        }
    }
}
