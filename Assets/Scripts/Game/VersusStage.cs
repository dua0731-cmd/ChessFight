using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.Game
{
    // R625, second look (11-13; the user on the first, flat panels with a drawn pawn icon: "뭔가 사진으로 그냥 가져다 붙여
    // 놓은 거 같은 느낌이야 퀄리티가 부족해"): the versus scene's 3D pawns - the players' own (the match's model and colours,
    // LastSceneFigure.WearPawnRushLook), one row of them turned toward the other side, under a warm key light with a rim
    // light behind each. One camera draws the row into Texture, laid out as the versus scene's 1280 x 720 stage: Stand puts
    // a pawn's feet at a stage point, so each card shows its own player through its part of the picture
    // (LoadingScreenView.Versus.cs).
    //
    // R1148 (12-23): the picture is clear round the pawns - they stand on the players' cards, over the hall - and the maple
    // and walnut board they stood on before is gone.
    //
    // Like LoadingStudio it lives far below the scenes and draws only when asked (Render), with its own light, haze and
    // ambient swapped in around the draw and the scene's directional lights switched off for it.
    public sealed class VersusStage
    {
        public const int PerTeam = 6;
        static readonly Vector3 Origin = new Vector3(0f, -1500f, 0f);
        const float StageWide = 1280f, StageTall = 720f, Fov = 24f;
        // A pawn this many stage pixels tall at scale 1 (the camera's distance follows the model's height): with its arms
        // down it is about as wide as a six-a-side panel's face (82 px), so each panel shows its whole player and none of
        // the next.
        public const float PawnPixels = 160f;
        // The camera's eye and aim heights, in pawn heights (R1185: from above, as the floor of Backdrops/DuelWarm is seen: make_duel_stages.py
        // draws it by these numbers).
        const float EyeHeight = 2.2f, AimHeight = .5f;
        static readonly Color Clear = new Color(.12f, .08f, .055f, 0f);
        // The rim behind each pawn, stronger behind black's (their dark slate would sink into the dark otherwise).
        static readonly Color RimWhite = new Color(1f, .92f, .78f), RimBlack = new Color(1f, .74f, .5f);
        static readonly float[] RimIntensity = { 6f, 13f }, PoolIntensity = { 7f, 10.5f };
        const float RimRange = 2.1f;
        // A warm spot over each pawn: light on its head and shoulders.
        static readonly Color PoolColor = new Color(1f, .87f, .66f);
        const float PoolRange = 6f, PoolAngle = 38f;
        // The pawn's height as it shows, over the renderers' bounds (the skinned model stands a little taller than its
        // bounds say): names clear its head by it (HeadTop).
        const float ShownOverBounds = 1.16f;
        public const float ShownPawnPixels = PawnPixels * ShownOverBounds;

        public RenderTexture Texture { get; private set; }
        public bool Built => root != null;

        GameObject root;
        Camera camera;
        Light key;
        readonly LastSceneFigure[] figures = new LastSceneFigure[PerTeam * 2];
        readonly Light[] rims = new Light[PerTeam * 2], pools = new Light[PerTeam * 2];
        readonly List<Light> hidden = new List<Light>();
        float pawnHeight = 2f;
        int sceneHandle = -1;

        public void Build(Transform parent, int width, int height)
        {
            root = new GameObject("Versus Stage");
            root.transform.SetParent(parent, false);
            root.transform.position = Origin;
            var t = root.transform;

            // the players: built now (while matching) so the start does not wait for twelve models
            for (int team = 0; team < 2; team++)
                for (int i = 0; i < PerTeam; i++)
                {
                    var figure = LastSceneFigure.Build(PieceKind.Pawn, team, t);
                    figure.WearPawnRushLook();
                    figure.Root.SetActive(false);
                    figures[team * PerTeam + i] = figure;
                    var rim = new GameObject("Rim").AddComponent<Light>();
                    rim.transform.SetParent(t, false);
                    rim.type = LightType.Point;
                    rim.color = team == 0 ? RimWhite : RimBlack;
                    rim.range = RimRange;
                    rim.intensity = RimIntensity[team];
                    rim.shadows = LightShadows.None;
                    rim.enabled = false;
                    rims[team * PerTeam + i] = rim;
                    var pool = new GameObject("Pool").AddComponent<Light>();
                    pool.transform.SetParent(t, false);
                    pool.type = LightType.Spot;
                    pool.color = PoolColor;
                    pool.range = PoolRange;
                    pool.spotAngle = PoolAngle;
                    pool.innerSpotAngle = PoolAngle * .45f;
                    pool.intensity = PoolIntensity[team];
                    pool.shadows = LightShadows.None;
                    pool.enabled = false;
                    pools[team * PerTeam + i] = pool;
                }
            // R1148: smooth at once (the sweep comes by once a second, and until then their faces showed)
            GameCharacters.SweepSkinned();
            pawnHeight = Height(figures[0]);

            // the key: warm, from the upper left in front
            key = new GameObject("Key").AddComponent<Light>();
            key.transform.SetParent(t, false);
            key.type = LightType.Directional;
            key.color = new Color(1f, .9f, .77f);
            key.intensity = 1.05f;
            key.shadows = LightShadows.None;
            key.transform.rotation = Quaternion.LookRotation(new Vector3(-.45f, -.75f, -.5f));
            key.enabled = false;

            Texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Versus Stage" };
            Texture.Create();
            var rig = new GameObject("Versus Camera");
            rig.transform.SetParent(t, false);
            camera = rig.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Clear;
            camera.fieldOfView = Fov;
            camera.aspect = StageWide / StageTall;
            camera.nearClipPlane = .5f;
            camera.farClipPlane = 80f;
            camera.allowHDR = false;
            camera.targetTexture = Texture;
            // far enough that a pawn is PawnPixels tall on the 720 px stage
            float distance = pawnHeight * StageTall / (2f * Mathf.Tan(Fov * .5f * Mathf.Deg2Rad) * PawnPixels);
            rig.transform.localPosition = new Vector3(0f, pawnHeight * EyeHeight, distance);
            rig.transform.LookAt(t.TransformPoint(new Vector3(0f, pawnHeight * AimHeight, 0f)));
        }

        // The model's height from its renderers (the camera is placed by it).
        static float Height(LastSceneFigure figure)
        {
            bool was = figure.Root.activeSelf;
            figure.Root.SetActive(true);
            figure.Place(Vector3.zero, Vector3.forward);
            var renderers = figure.Root.GetComponentsInChildren<Renderer>();
            float top = 0f, bottom = 0f;
            bool any = false;
            foreach (var r in renderers)
            {
                var b = r.bounds;
                if (!any) { top = b.max.y; bottom = b.min.y; any = true; }
                else { top = Mathf.Max(top, b.max.y); bottom = Mathf.Min(bottom, b.min.y); }
            }
            figure.Root.SetActive(was);
            float h = top - bottom;
            return any && h > .3f && h < 10f ? h : 2f;
        }

        public LastSceneFigure Figure(int team, int index) => figures[Mathf.Clamp(team, 0, 1) * PerTeam + Mathf.Clamp(index, 0, PerTeam - 1)];

        public void HideAll()
        {
            for (int i = 0; i < figures.Length; i++)
            {
                if (figures[i] != null) figures[i].Root.SetActive(false);
                if (rims[i] != null) rims[i].gameObject.SetActive(false);
                if (pools[i] != null) pools[i].gameObject.SetActive(false);
            }
        }

        // Stands a team's `index`-th pawn with its feet at stage point `feet` (pixels of the 1280 x 720
        // stage, y down), turned `yaw` (radians) from facing the camera, `scale` times its size.
        public void Stand(int team, int index, Vector2 feet, float yaw, float scale)
        {
            if (camera == null) return;
            int k = Mathf.Clamp(team, 0, 1) * PerTeam + Mathf.Clamp(index, 0, PerTeam - 1);
            var figure = figures[k];
            if (figure == null) return;
            var ray = camera.ViewportPointToRay(new Vector3(feet.x / StageWide, 1f - feet.y / StageTall, 0f));
            var t = root.transform;
            // where the ray meets the ground (y = 0 in the stage's space)
            Vector3 from = t.InverseTransformPoint(ray.origin), along = t.InverseTransformDirection(ray.direction);
            float s = along.y < -1e-4f ? -from.y / along.y : 0f;
            var spot = from + along * s;
            figure.Root.SetActive(true);
            figure.Root.transform.localScale = Vector3.one * scale;
            var eye = t.InverseTransformPoint(camera.transform.position);
            figure.Place(spot, new Vector3(eye.x, spot.y, eye.z));
            figure.Pose(new FigurePose { Yaw = yaw });
            var rim = rims[k];
            rim.gameObject.SetActive(true);
            // behind the pawn, a little to the side it turns from, at its head's height
            rim.transform.localPosition = spot + new Vector3(-Mathf.Sign(yaw) * .3f * scale, pawnHeight * 1.05f * scale, -.75f * scale);
            rim.range = RimRange * scale;
            // high over the pawn, a little in front, pointing at its feet
            var pool = pools[k];
            pool.gameObject.SetActive(true);
            pool.transform.localPosition = spot + new Vector3(0f, pawnHeight * 2.3f * scale, .5f * scale);
            pool.transform.LookAt(root.transform.TransformPoint(spot));
            pool.range = PoolRange * scale;
        }

        public void Pose(int team, int index, in FigurePose pose) => Figure(team, index).Pose(pose);

        // Draws one frame into Texture with the stage's own light, haze and ambient, then restores the scene's.
        public void Render()
        {
            if (camera == null || Texture == null) return;
            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (active != sceneHandle)
            {
                sceneHandle = active;
                hidden.Clear();
                foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (light.type == LightType.Directional && !light.transform.IsChildOf(root.transform)) hidden.Add(light);
            }
            bool fog = RenderSettings.fog;
            var ambientMode = RenderSettings.ambientMode;
            Color sky = RenderSettings.ambientSkyColor, equator = RenderSettings.ambientEquatorColor, ground = RenderSettings.ambientGroundColor;
            var ambientLight = RenderSettings.ambientLight;
            // R1118: the ambient harmonics too. Unity makes them from the gradient the moment it is set (ZoneLight.Gradient
            // reads them back that way) and putting the mode back does not make the sky's again: the match scene behind
            // this stage kept the stage's dark brown ambient for the whole race (the 12-18 build test: "전체적으로 너무 어두워").
            var probe = RenderSettings.ambientProbe;
            float reflection = RenderSettings.reflectionIntensity;
            var on = new List<Light>();
            foreach (var light in hidden)
                if (light != null && light.enabled) { light.enabled = false; on.Add(light); }

            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.40f, .35f, .30f);
            RenderSettings.ambientEquatorColor = new Color(.28f, .23f, .19f);
            RenderSettings.ambientGroundColor = new Color(.14f, .11f, .08f);
            RenderSettings.reflectionIntensity = .35f;
            key.enabled = true;
            foreach (var rim in rims) if (rim != null && rim.gameObject.activeSelf) rim.enabled = true;
            foreach (var pool in pools) if (pool != null && pool.gameObject.activeSelf) pool.enabled = true;
            camera.Render();
            foreach (var pool in pools) if (pool != null) pool.enabled = false;
            foreach (var rim in rims) if (rim != null) rim.enabled = false;
            key.enabled = false;

            foreach (var light in on) light.enabled = true;
            RenderSettings.fog = fog;
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
            if (ambientMode == AmbientMode.Flat) RenderSettings.ambientLight = ambientLight;
            ChessFight.Game.ZoneLight.PutBackAmbient(probe);   // last: the colours put back above may have made them again
            RenderSettings.reflectionIntensity = reflection;
        }

        public void Dispose()
        {
            if (root != null) Object.Destroy(root);
            root = null;
            camera = null;
            if (Texture != null) { Texture.Release(); Object.Destroy(Texture); Texture = null; }
        }
    }
}
