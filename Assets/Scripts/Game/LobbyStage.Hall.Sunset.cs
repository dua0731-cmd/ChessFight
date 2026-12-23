using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.Game
{
    // R552 (승규 "원형 창문에서 회전을 하며 빛이 수학적으로 계산이 되며 빛은 인트로 씬에 있는 이런 노을 빛이
    // 실시간으로 렌더 되게 해줘"): the kingdom hall at sunset, lit like the intro (IntroStage.cs "Sunset Light").
    // A low warm sun stands behind the stair end; its real-time shadows let it in through the round window and over
    // the walls. The intro's sunset sky is laid round the hall (HallSunsetSky.shader). The window's tracery turns
    // slowly (Rose_Tracery, whose origin is the window's centre). The light's shafts in the air are ray-marched every
    // frame (RoseShafts.shader) from the same sun, the same turn and the sun's shadow map.
    // R563 (승규 "회전 창문이 좀 밋밋해 빛 그래픽도 별로고", then "플레이어가 압도 할만한 느낌"): the great rose (6.9 m
    // across, Kit/stair_end.py), gothic tracery and stained glass (Rose_Glass) that glows and turns with it. The glass
    // casts no shadow, so the sun comes through it; the shafts read the window's coloured pattern (RosePattern.png,
    // Kit/rose_pattern.py), drift with dust and lay the window's colours on the stage.
    // R1136: this sun lights the board, the pieces, the armillary sphere and, through HallSurface.shader, the floor; what it
    // and the sky, the windows and the lanterns do to the rest of the hall is baked (HallV2/hall_bake.py, the same sun).
    public sealed partial class LobbyStage
    {
        // Where the sun stands: degrees from +Z (the stair end) towards +X, and above the horizon. R563: the beam through
        // the great rose's centre (7.8 m up) comes down on the stage; R1135: 6 and 27 before, now that the board stands
        // nearer the camera it takes a lower sun to land on my pawn, and a little more to the left so that the empty spot
        // right of it stays out of the light (R595).
        const float HallSunAzimuth = 7f, HallSunElevation = 17.5f;
        // degrees a second. R619: 0, the armillary sphere in front of it turns instead (LobbyStage.Hall.Armillary.cs); was 8
        const float RoseTurnSpeed = 0f;
        const float RosePatternHalf = 2.4984f, RosePatternPixels = 1024f; // RosePattern.png: +-ROSE_HOLE m (rose_pattern.py); R590: 3.47 x 0.72
        const float SunAngularRadius = .00465f;                           // radians: the sun's disc
        const float ShaftLength = 30f, ShaftWidth = 5.3f;                  // the cylinder the shafts are drawn on
        // R1135: .03 before; the camera looks up the beam now. R1136: spread wider (ShaftForward, .55 before), so that looking
        // into the sun it no longer veils the rose, the armillary sphere and its king
        const float ShaftDensity = .038f, ShaftForward = .3f;
        static readonly float[] ShaftSteps = { 7f, 10f, 14f };            // by quality (Finery); R1136: a block of four pixels shares its steps (10, 16, 24 before)
        static readonly Vector4 ShaftNearFade = new Vector4(7.6f, 12.6f, .3f, 0f);   // the air before the party stays clear
        static readonly Vector4 ShaftRoseFade = new Vector4(3f, 9f, .05f, .45f);   // R1136: and at the window and over it, so that its glass and the sphere read
        const float ShaftSurface = 1f;                                    // the window's colours laid on the floor
        // R620 (승규 picked "B 꿀빛 샴페인" of five light colours captured in Play): the purple-pink light (glass tint
        // .75, the intro's orange sun 0xFF9C58) fought the gold armillary, mocha stone and red carpets. A light honey sun
        // and only a little of the glass's colour in the light; the panes themselves still glow in their colours.
        const int HallSunColor = 0xFFC98A;
        // RoseShafts _Tint (shader default .75). R621: .15 -> .45 now the glass (and RosePattern.png) is warm, so the
        // floor shows the window's honey and amber panes
        const float ShaftGlassTint = .45f;
        // R1136: in the air hardly any of it, and the sun's own honey half as deep: laid over the stone behind, the full colours
        // turned the wall and the left stairs orange
        const float ShaftAirTint = .06f, ShaftAirPale = .45f;

        Transform rose;
        Quaternion roseBase;
        Vector3 roseAxis;
        Vector4 roseShape;
        Material hallSky, roseShafts;

        // The way the sunlight travels (from the sun into the hall).
        static Vector3 HallSunTravel()
        {
            float a = HallSunAzimuth * Mathf.Deg2Rad, e = HallSunElevation * Mathf.Deg2Rad;
            return -new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e));
        }

        void HallSunset(Transform root)
        {
            var travel = HallSunTravel();
            var sunColor = MenuArt.Hex(HallSunColor);
            var sun = new GameObject("Hall Sunset").AddComponent<Light>();
            sun.transform.SetParent(root, false);
            sun.transform.rotation = Quaternion.LookRotation(travel);
            sun.type = LightType.Directional;
            sun.color = sunColor;
            sun.intensity = 3.6f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1f;
            LightOnly(sun, HallLayer | BoardLayer | PartyLayer);
            RenderSettings.sun = sun;

            // The intro's fills, for what stands in the hall with URP's own materials (R1136: the board and the armillary
            // sphere; the walls have their light baked): a soft front light, and the dusk sky through the glass vault.
            // R1135: .4 before, when it lit the pieces too; without them the hall can have its cream stone's full light.
            // R1136: they are half as strong as they were for the walls (.75, .25, .8): the board's maple and mahogany showed as
            // yellow and orange, and the rose's sunlight on them did not
            HallFill(root, "Hall Front", 0xFFF4E6, .38f, new Vector3(-.2f, -.45f, .87f));
            HallFill(root, "Hall Dusk", 0xFFE9D2, .14f, new Vector3(.1f, -1f, .15f));   // R1136: 0xC9B8FF turned the mahogany frame pink
            // R587 (승규 "벽", reference_side_windows.webp: warm cream walls): the side walls face across the hall, so
            // neither the sun behind the stairs nor the front fill reached them and they read dark brown. A warm fill
            // from each side, nearly level (a steeper one lit a bright spot in the polished floor).
            for (int s = -1; s <= 1; s += 2)
                HallFill(root, "Hall Side", 0xFFD6A8, .42f, new Vector3(-s, -.1f, .15f));
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = MenuArt.Hex(0x9A7A5A) * .75f;
            RenderSettings.ambientEquatorColor = MenuArt.Hex(0x5A4030) * .75f;
            RenderSettings.ambientGroundColor = MenuArt.Hex(0x1E140C);

            var skyShader = Resources.Load<Shader>("Lobby/KingdomHall/HallSunsetSky");
            var image = Resources.Load<Texture2D>("Intro/SunsetSky");
            if (skyShader != null && image != null)
            {
                hallSky = new Material(skyShader) { name = "Hall sunset sky" };
                hallSky.SetTexture("_MainTex", image);
                hallSky.SetVector("_SunAngles", new Vector4(HallSunAzimuth, HallSunElevation, 0f, 0f));
                RenderSettings.skybox = hallSky;
                view.clearFlags = CameraClearFlags.Skybox;
            }
            else
            {
                view.clearFlags = CameraClearFlags.SolidColor;
                view.backgroundColor = MenuArt.Hex(0xE8A070);
            }

            rose = castle.transform.Find("Rose_Tracery");
            HallShared(travel);   // R1136: what the hall's own shaders know of its light
            if (rose == null) return;
            roseBase = rose.rotation;
            roseAxis = root.forward;   // the window looks down the hall: it turns about the hall's length
            roseShape = new Vector4(RosePatternHalf, RosePatternPixels, 0f, SunAngularRadius);
            var pane = castle.transform.Find("Rose_Glass");
            if (pane != null) pane.SetParent(rose, true);   // turns with the tracery (same origin, the window's centre)
            var shaftShader = Resources.Load<Shader>("Lobby/KingdomHall/RoseShafts");
            var pattern = Resources.Load<Texture2D>("Lobby/KingdomHall/RosePattern");
            if (shaftShader == null || pattern == null) return;
            roseShafts = new Material(shaftShader) { name = "Rose window shafts" };
            roseShafts.SetVector("_SunColor", (Vector4)Color.Lerp(sunColor.linear, Color.white, ShaftAirPale));
            roseShafts.SetFloat("_Density", ShaftDensity);
            roseShafts.SetFloat("_Tint", ShaftAirTint);
            roseShafts.SetFloat("_G", ShaftForward);
            roseShafts.SetFloat("_Surface", ShaftSurface);
            roseShafts.SetTexture("_RosePattern", pattern);
            roseShafts.SetVector("_WinCentre", rose.position);
            roseShafts.SetVector("_WinRight", root.right);
            roseShafts.SetVector("_WinUp", root.up);
            roseShafts.SetVector("_WinNormal", -root.forward);
            roseShafts.SetVector("_SunDir", travel);
            roseShafts.SetVector("_WinShape", roseShape);
            roseShafts.SetVector("_NearFade", ShaftNearFade);
            roseShafts.SetVector("_RoseFade", ShaftRoseFade);
            HallDust(root, rose.position, travel);
            if (dust != null) dust.layer = UnseenLayer;   // R1136: not in the pictures the floor and the gold mirror

            // From just outside the window down along the light and past the camera.
            var box = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            box.name = "Rose Window Shafts";
            box.layer = UnseenLayer;
            Destroy(box.GetComponent<Collider>());
            box.transform.SetParent(root, false);
            box.transform.SetPositionAndRotation(rose.position + travel * (ShaftLength / 2f - 1f), Quaternion.FromToRotation(Vector3.up, travel));
            box.transform.localScale = new Vector3(ShaftWidth, ShaftLength / 2f, ShaftWidth);   // Unity's cylinder is 1 wide, 2 tall
            var r = box.GetComponent<MeshRenderer>();
            r.sharedMaterial = roseShafts;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        // R584 (승규 "이제 거기서 은은한 노을 빛이 약하게 늘어 올 수 있게 해"): a faint low sunset through the side
        // windows. The sun stands a little towards +X, so the +X wall's eight windows (measured on Window_Glass,
        // Kit/stair_end.py side_walls: x 9.586, z 1.89..6.77 m, 1.38 m wide) each get a weak warm spot outside them,
        // low and leaning down the hall away from the stair end. Its soft shadows keep it to the opening and lay
        // the leading's diamonds in long stretched patches across the floor towards the middle of the hall.
        // R1136: on the floor and the walls they are baked; two of the spots stay, for the board alone.
        static readonly float[] HallSideWindows = { -21.80f, -18.55f, -13.62f, -10.37f, -5.45f, -2.19f, 2.73f, 5.99f };
        static readonly float[] HallBoardWindows = { -2.19f, 2.73f };
        const float SideWindowX = 9.586f, SideWindowY = 4.33f;
        static readonly Vector3 WindowSunTravel = new Vector3(-.85f, -.42f, -.32f);   // into the hall, down, away from the stairs
        const int WindowSunColor = 0xFFA860;     // R621 (승규 "창문 이 마름모에서 바닥에 그려지는 노을 빛도 그려줘"): was 0xFFB27A
        const float WindowSunIntensity = 180f;   // R621: 70 -> 180, the diamonds clear on the floor. R585 (승규 "창문에 들어오는 빛이 약해 더 세게"): was 28 (the sun is 3.6)
        const float WindowSunBack = 3f, WindowSunRange = 20f, WindowSunAngle = 70f;

        // R1135: each light's own picture of its window, drawn once (WindowMask.shader), instead of a shadow map of the whole
        // hall for each of the eight, every frame (a sixth of the lobby's time on a laptop's graphics chip).
        const int WindowCookieSize = 512;
        const float WindowStoneX = 8.75f;   // the outer wall begins this far from the hall's middle
        readonly List<RenderTexture> windowCookies = new List<RenderTexture>();

        RenderTexture WindowCookie(Light spot, Material mask)
        {
            var picture = new RenderTexture(WindowCookieSize, WindowCookieSize, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = "Window light", wrapMode = TextureWrapMode.Clamp, useMipMap = false
            };
            var place = Matrix4x4.TRS(spot.transform.position, spot.transform.rotation, new Vector3(1f, 1f, -1f)).inverse;
            var draw = new CommandBuffer { name = "Window light" };
            draw.SetRenderTarget(picture);
            draw.ClearRenderTarget(true, true, Color.white);
            draw.SetViewProjectionMatrices(place, Matrix4x4.Perspective(spot.spotAngle, 1f, .2f, 12f));
            foreach (var r in castle.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.name.StartsWith("Middle_") || r.bounds.extents.x + Mathf.Abs(r.bounds.center.x) < WindowStoneX) continue;
                for (int i = 0; i < r.sharedMaterials.Length; i++) draw.DrawRenderer(r, mask, i, 0);
            }
            Graphics.ExecuteCommandBuffer(draw);
            draw.Release();
            windowCookies.Add(picture);
            return picture;
        }

        void HallWindowSun(Transform root)
        {
            var travel = WindowSunTravel.normalized;
            var maskShader = Resources.Load<Shader>("Lobby/KingdomHall/WindowMask");
            var mask = maskShader != null ? new Material(maskShader) : null;
            if (mask != null) mask.SetFloat("_KeepX", WindowStoneX);
            foreach (float z in HallBoardWindows)
            {
                var spot = new GameObject("Window Sunset").AddComponent<Light>();
                spot.transform.SetParent(root, false);
                spot.transform.localPosition = new Vector3(SideWindowX, SideWindowY, z) - travel * WindowSunBack;
                spot.transform.localRotation = Quaternion.LookRotation(travel);
                spot.type = LightType.Spot;
                spot.color = MenuArt.Hex(WindowSunColor);
                spot.intensity = WindowSunIntensity;
                spot.range = WindowSunRange;
                spot.spotAngle = WindowSunAngle;
                spot.innerSpotAngle = WindowSunAngle * .6f;
                LightOnly(spot, BoardLayer);
                if (mask != null) { spot.cookie = WindowCookie(spot, mask); continue; }
                spot.shadows = LightShadows.Soft;
                spot.shadowStrength = 1f;        // R621: crisp diamonds (was .9)
                spot.shadowNearPlane = .2f;
            }
            if (mask != null) Destroy(mask);
        }

        void HallFill(Transform root, string name, int color, float intensity, Vector3 travel)
        {
            var fill = new GameObject(name).AddComponent<Light>();
            fill.transform.SetParent(root, false);
            fill.transform.rotation = Quaternion.LookRotation(travel);
            fill.type = LightType.Directional;
            fill.color = MenuArt.Hex(color);
            fill.intensity = intensity;
            fill.shadows = LightShadows.None;
        }

        // The tracery turns; the shafts are told the same turn so the light in the air matches its shadows.
        void TickHall(float t)
        {
            TickArmillary(t);
            TickHallLight(t);
            if (rose == null) return;
            float turn = Mathf.Repeat(t * RoseTurnSpeed, 360f);
            rose.rotation = Quaternion.AngleAxis(turn, roseAxis) * roseBase;
            if (roseShafts == null) return;
            roseShape.z = turn * Mathf.Deg2Rad;
            roseShafts.SetVector("_WinShape", roseShape);
        }

        void DisposeHall()
        {
            if (hallSky != null) Destroy(hallSky);
            if (roseShafts != null) Destroy(roseShafts);
            foreach (var picture in windowCookies) if (picture != null) { picture.Release(); Destroy(picture); }
            windowCookies.Clear();
            DisposeHallPaint();
        }
    }
}
