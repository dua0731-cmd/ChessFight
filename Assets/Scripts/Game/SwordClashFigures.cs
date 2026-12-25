using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.Game
{
    // R977 (사용자, R976 VS 화면 사진과 함께 "7번 시작": the flat chess icons standing on the photographed board read as
    // pasted on): the Sword Fight clash's pieces as the match's own 3D models (LastSceneFigure: Resources/MenuPieces with
    // the team's skin, as Pawn Rush's versus stage and the menus show them), one transparent picture per piece, side and
    // facing. Each is drawn once far below the scenes, its feet near the picture's foot (so the clash's contact shadows
    // and reflections, made for a figure standing on its box's foot, still fit), lit like a stage: a warm key from the
    // front, a soft fill and a warm rim from behind (R1148; it was each side's blue and red). Warm draws one
    // missing picture a call, so the picks' screens can make them ahead of the clash a frame at a time.
    public sealed class SwordClashFigures
    {
        const int Size = 768, Probe = 128;
        const float Fov = 18f;
        // the picture's side over the figure's height (or width, if wider): a little room round it
        const float Margin = 1.06f;
        // the arms a little down from the model's own (straight out), a slight lean in: ready, and narrow enough to stand
        // side by side
        const float ArmPose = -.5f, LeanPose = .06f;
        // how far round toward its side's foe a piece turns (x over z of where it looks, from in front of it)
        const float Turn = .7f;
        // the skinned models stand a little taller than their renderers' bounds say (VersusStage.ShownOverBounds)
        const float ShownOverBounds = 1.16f;
        static readonly Vector3 Origin = new Vector3(0f, -1800f, 0f);
        static readonly Color Clear = new Color(.04f, .04f, .05f, 0f);
        static readonly Color KeyColor = new Color(1f, .92f, .8f), FillColor = new Color(.85f, .82f, .78f);
        // R1148: the hall's light on both sides (they were the teams' blue and red)
        static readonly Color RimUs = new Color(1f, .9f, .72f), RimThem = new Color(1f, .68f, .46f);

        readonly Dictionary<int, RenderTexture> pictures = new Dictionary<int, RenderTexture>();
        GameObject root;
        Camera camera;
        Light key, fill, rim;

        static int Key(PieceKind kind, int team, bool ours) => ((int)kind * 2 + (team == 1 ? 1 : 0)) * 2 + (ours ? 1 : 0);

        // The picture of `kind` in `team`'s skin, on our side (facing screen right, a blue rim) or theirs (facing left, a
        // red rim); drawn now if it is not yet. Null for a pawn (no pick) or when the model cannot be built.
        public Texture Get(PieceKind kind, int team, bool ours)
        {
            if (kind == PieceKind.Pawn) return null;
            if (pictures.TryGetValue(Key(kind, team, ours), out var done) && done != null && done.IsCreated()) return done;
            return Draw(kind, team, ours);
        }

        // Draws at most one of these that is still missing; true once all are there.
        public bool Warm(IReadOnlyList<PieceKind> kinds, int team, bool ours)
        {
            foreach (var kind in kinds)
            {
                if (kind == PieceKind.Pawn) continue;
                if (pictures.TryGetValue(Key(kind, team, ours), out var done) && done != null && done.IsCreated()) continue;
                Draw(kind, team, ours);
                return false;
            }
            return true;
        }

        public void Dispose()
        {
            foreach (var picture in pictures.Values)
                if (picture != null)
                {
                    picture.Release();
                    Object.Destroy(picture);
                }
            pictures.Clear();
            if (root != null) Object.Destroy(root);
            root = null;
            if (probe != null) Object.Destroy(probe);
            probe = null;
        }

        void Build()
        {
            root = new GameObject("Sword Clash Figures");
            root.transform.position = Origin;
            var t = root.transform;
            var rig = new GameObject("Camera");
            rig.transform.SetParent(t, false);
            camera = rig.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Clear;
            camera.fieldOfView = Fov;
            camera.aspect = 1f;
            camera.nearClipPlane = .3f;
            camera.farClipPlane = 60f;
            camera.allowHDR = false;
            camera.allowMSAA = true;
            key = Directional(t, "Key", KeyColor, 1.25f);
            fill = Directional(t, "Fill", FillColor, .45f);
            rim = Directional(t, "Rim", RimUs, 1.6f);
        }

        static Light Directional(Transform parent, string name, Color color, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            light.enabled = false;
            return light;
        }

        RenderTexture Draw(PieceKind kind, int team, bool ours)
        {
            if (root == null) Build();
            var t = root.transform;
            LastSceneFigure figure;
            try { figure = LastSceneFigure.Build(kind, team == 1 ? 1 : 0, t); }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Loading] 결투 화면 기물 모델을 만들지 못했습니다: " + kind + " - " + e.Message);
                return null;
            }
            if (figure == null) return null;
            // R1148: smooth, as it is in the match (drawn and gone before the once-a-second sweep, it kept its flat faces)
            GameCharacters.SweepSkinned();
            foreach (var part in figure.Root.GetComponentsInChildren<Renderer>(true))
            {
                part.shadowCastingMode = ShadowCastingMode.Off;
                part.receiveShadows = false;
            }
            // the camera looks along +z from in front (-z): screen right is +x
            float side = ours ? 1f : -1f;
            figure.Place(Vector3.zero, new Vector3(side * Turn * 6f, 0f, -6f));
            figure.Pose(new FigurePose { Arm = ArmPose, Lean = LeanPose });

            // frame it: the whole figure in a square, its feet just above the picture's foot
            var bounds = new Bounds();
            bool any = false;
            foreach (var r in figure.Root.GetComponentsInChildren<Renderer>())
            {
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            if (!any) { Object.Destroy(figure.Root); return null; }
            Vector3 low = t.InverseTransformPoint(bounds.min), high = t.InverseTransformPoint(bounds.max);
            float tall = (high.y - low.y) * ShownOverBounds, wide = (high.x - low.x) * 1.08f;
            // a first, generous frame from the renderers' bounds (larger than the model shows, the skinned parts'
            // bounds especially), then a small draw to find where the figure really is and the frame drawn round that
            float view = Mathf.Max(tall, wide) * 1.25f;
            Frame(new Vector2((low.x + high.x) * .5f, low.y + tall * .5f), view);

            // the lights, turned from the camera: the key high from the front and the side the piece looks to, the fill
            // low from the other side, the rim from behind and above
            key.transform.localRotation = Quaternion.LookRotation(new Vector3(-side * .5f, -.55f, 1f));
            fill.transform.localRotation = Quaternion.LookRotation(new Vector3(side * .7f, -.1f, .8f));
            rim.transform.localRotation = Quaternion.LookRotation(new Vector3(-side * .35f, -.45f, -1f));
            rim.color = ours ? RimUs : RimThem;

            if (Measure(out var seen))
            {
                // `seen`: the figure's box on the plane through its spot (x across, y up, in the rig's space)
                float fit = Mathf.Max(seen.height, seen.width) * Margin;
                // its feet 1.5 % of the picture over its foot, centred across
                Frame(new Vector2(seen.center.x, seen.yMin - fit * .015f + fit * .5f), fit);
            }

            var target = RenderTexture.GetTemporary(new RenderTextureDescriptor(Size, Size, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 });
            var picture = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32) { name = "Sword clash " + kind + (ours ? " ours" : " theirs") };
            picture.Create();
            Render(target);
            Graphics.Blit(target, picture);
            RenderTexture.ReleaseTemporary(target);

            figure.Root.SetActive(false);
            Object.Destroy(figure.Root);
            int k = Key(kind, team, ours);
            if (pictures.TryGetValue(k, out var old) && old != null) { old.Release(); Object.Destroy(old); }
            pictures[k] = picture;
            return picture;
        }

        // The camera level, looking along +z, its square view `view` across at the figure's plane (z = 0) round `centre`.
        void Frame(Vector2 centre, float view)
        {
            float distance = view * .5f / Mathf.Tan(Fov * .5f * Mathf.Deg2Rad);
            camera.transform.localPosition = new Vector3(centre.x, centre.y, -distance);
            camera.transform.localRotation = Quaternion.identity;
            frameCentre = centre;
            frameView = view;
        }

        Vector2 frameCentre;
        float frameView;
        Texture2D probe;

        // Draws the frame small and finds the figure's covered pixels: their box, put back on the figure's plane.
        bool Measure(out Rect seen)
        {
            seen = default;
            var small = RenderTexture.GetTemporary(Probe, Probe, 24, RenderTextureFormat.ARGB32);
            Render(small);
            if (probe == null) probe = new Texture2D(Probe, Probe, TextureFormat.RGBA32, false);
            var was = RenderTexture.active;
            RenderTexture.active = small;
            probe.ReadPixels(new Rect(0, 0, Probe, Probe), 0, 0);
            probe.Apply(false);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(small);
            var pixels = probe.GetPixels32();
            int x0 = Probe, y0 = Probe, x1 = -1, y1 = -1;
            for (int y = 0; y < Probe; y++)
                for (int x = 0; x < Probe; x++)
                    if (pixels[y * Probe + x].a > 24)
                    {
                        if (x < x0) x0 = x;
                        if (x > x1) x1 = x;
                        if (y < y0) y0 = y;
                        if (y > y1) y1 = y;
                    }
            if (x1 < 0) return false;
            // texture rows run up from the foot; a pixel's edges, not its middle
            float Across(float px) => frameCentre.x + (px / Probe - .5f) * frameView;
            float Up(float px) => frameCentre.y + (px / Probe - .5f) * frameView;
            seen = Rect.MinMaxRect(Across(x0), Up(y0), Across(x1 + 1), Up(y1 + 1));
            return seen.width > .01f && seen.height > .01f;
        }

        // One frame with this rig's own lights and ambient, the scene's directional lights off for it, then the scene's
        // back as it was.
        void Render(RenderTexture target)
        {
            var off = new List<Light>();
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.enabled && light.type == LightType.Directional && !light.transform.IsChildOf(root.transform))
                {
                    light.enabled = false;
                    off.Add(light);
                }
            bool fog = RenderSettings.fog;
            var ambientMode = RenderSettings.ambientMode;
            Color sky = RenderSettings.ambientSkyColor, equator = RenderSettings.ambientEquatorColor, ground = RenderSettings.ambientGroundColor;
            var probe = RenderSettings.ambientProbe;   // R1118: as LoadingStudio.Render - the gradient makes them at once
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.42f, .4f, .38f);
            RenderSettings.ambientEquatorColor = new Color(.3f, .28f, .26f);
            RenderSettings.ambientGroundColor = new Color(.12f, .11f, .1f);
            key.enabled = fill.enabled = rim.enabled = true;
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = null;
            key.enabled = fill.enabled = rim.enabled = false;
            RenderSettings.fog = fog;
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
            ChessFight.Game.ZoneLight.PutBackAmbient(probe);
            foreach (var light in off) if (light != null) light.enabled = true;
        }
    }
}
