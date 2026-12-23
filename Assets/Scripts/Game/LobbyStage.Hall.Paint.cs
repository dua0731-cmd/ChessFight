using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.Game
{
    // R1136 (the user, 2026-12-23: "고치지 말고 그냥 다른세션에서 로비 맵 그래픽을 업그래이드 시키자"): the kingdom hall's looks made
    // anew. The stone, marble, carpet, velvet, gold and wood are tiling pictures in real metres (colour with smoothness, relief
    // with hollows) in place of one stretched bake a mesh; the hall's light - sky, windows, low sun, lanterns and all that
    // bounces between the stones - is traced once in Blender and read from HK_Light.png and the carved pieces' corners
    // (HallSurface.shader; how both are made: ArtSource/Lobby/KingdomInterior/HallV2/README.md). What was chosen before stays:
    // mocha limestone (R618), honey light (R620), amber rose (R621), glass vault (R588), diamond leading (R553, R582).
    public sealed partial class LobbyStage
    {
        const string HallSkinPath = "Lobby/KingdomHall/Skin/";

        struct HallSkin
        {
            public string Mesh, Pictures;                 // the end of the mesh's name; its pair of pictures
            public int Tint;
            public float Metal, Gloss, Bump, Pile;
            public bool Sunlit, Mirror;                   // lies on the floor in the rose's sunbeam; is polished
            public int Turn;                              // what is drawn first hides what comes after it: the small and near before the large and far
        }

        static readonly HallSkin[] HallSkins =
        {
            new HallSkin { Mesh = "_Blocks", Pictures = "HK_Blocks", Tint = 0xFFFFFF, Gloss = 1f, Bump = 1f, Turn = 3 },
            new HallSkin { Mesh = "_Stone", Pictures = "HK_Stone", Tint = 0xFFFFFF, Gloss = 1f, Bump = 1f, Turn = 2 },
            new HallSkin { Mesh = "Hall_Vault", Pictures = "HK_Stone", Tint = 0xFFFFFF, Gloss = 1f, Bump = 1f, Turn = 5 },
            new HallSkin { Mesh = "Rose_Tracery", Pictures = "HK_Stone", Tint = 0xFFFFFF, Gloss = 1f, Bump = 1f, Turn = 2 },
            new HallSkin { Mesh = "Hall_Floor", Pictures = "HK_Marble", Tint = 0xDCD3C8, Gloss = 1f, Bump = 1f, Sunlit = true, Mirror = true, Turn = 4 },
            new HallSkin { Mesh = "Stair_Carpet", Pictures = "HK_Carpet", Tint = 0xFFFFFF, Gloss = 1f, Bump = 1f, Pile = .8f, Turn = 1 },
            new HallSkin { Mesh = "Runner_Stair", Pictures = "HK_Carpet", Tint = 0xFFFFFF, Gloss = 1f, Bump = 1f, Pile = .8f, Sunlit = true, Turn = 1 },
            new HallSkin { Mesh = "Runner_Gate", Pictures = "HK_Carpet", Tint = 0xFFFFFF, Gloss = 1f, Bump = 1f, Pile = .8f, Sunlit = true, Turn = 1 },
            new HallSkin { Mesh = "_Velvet", Pictures = "HK_Velvet", Tint = 0xFFFFFF, Gloss = 1f, Bump = 1f, Pile = 1.2f, Turn = 1 },
            new HallSkin { Mesh = "_Gold", Pictures = "HK_Gold", Tint = 0xFFFFFF, Metal = 1f, Gloss = .88f, Bump = 1f, Mirror = true, Turn = 1 },
            new HallSkin { Mesh = "_Trim", Pictures = "HK_Gold", Tint = 0xF0D8B0, Metal = .55f, Gloss = .62f, Bump = 1f, Mirror = true, Turn = 1 },
            new HallSkin { Mesh = "_Wood", Pictures = "HK_Wood", Tint = 0xFFFFFF, Gloss = .85f, Bump = 1f, Mirror = true, Turn = 1 },
        };

        readonly List<Material> hallPaint = new List<Material>();

        void HallPaint()
        {
            var shader = Resources.Load<Shader>("Lobby/KingdomHall/HallSurface");
            var light = Resources.Load<Texture2D>(HallSkinPath + "HK_Light");
            var made = new Material[HallSkins.Length];
            foreach (var r in castle.GetComponentsInChildren<Renderer>())
            {
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                int k = System.Array.FindIndex(HallSkins, s => r.name.EndsWith(s.Mesh));
                if (k < 0 || shader == null) continue;
                if (made[k] == null)
                {
                    var s = HallSkins[k];
                    var m = made[k] = new Material(shader) { name = "Hall " + s.Mesh.TrimStart('_') };
                    m.SetTexture("_MainTex", Resources.Load<Texture2D>(HallSkinPath + s.Pictures + "_Albedo"));
                    m.SetTexture("_Relief", Resources.Load<Texture2D>(HallSkinPath + s.Pictures + "_Normal"));
                    if (light != null) m.SetTexture("_LightTex", light);
                    m.SetColor("_Tint", MenuArt.Hex(s.Tint));
                    m.SetFloat("_Metal", s.Metal);
                    m.SetFloat("_Gloss", s.Gloss);
                    m.SetFloat("_Bump", s.Bump);
                    m.SetFloat("_Pile", s.Pile);
                    if (s.Sunlit) m.EnableKeyword("HALL_SUNLIT");
                    if (s.Mirror) m.EnableKeyword("HALL_MIRROR");
                    m.renderQueue = (int)RenderQueue.Geometry + 10 * s.Turn;     // after the party and the board (2000), before the cut-out (2450)
                    hallPaint.Add(m);
                }
                r.sharedMaterial = made[k];
            }
        }

        // For what turns in the hall and so has no light of its own baked (the armillary sphere): the same polish and the same
        // mirror, in one even light.
        const int HallLooseLight = 0xD8C4AE;

        Material HallLoose(string name, int color, float gloss, float metal)
        {
            var shader = Resources.Load<Shader>("Lobby/KingdomHall/HallSurface");
            if (shader == null) return PieceFigure.Lit(MenuArt.Hex(color), gloss, metal);
            var m = new Material(shader) { name = "Hall " + name };
            m.SetColor("_Tint", MenuArt.Hex(color));
            m.SetFloat("_Metal", metal);
            m.SetFloat("_Gloss", gloss);
            m.SetColor("_Loose", MenuArt.Hex(HallLooseLight));
            m.EnableKeyword("HALL_MIRROR");
            m.renderQueue = (int)RenderQueue.Geometry + 10;
            hallPaint.Add(m);
            return m;
        }

        // ---------- glass ----------

        // The side windows' leaded panes with the evening behind them (R582), the great rose's stained glass (R563, R621), the
        // lanterns' honey glass round a live flame (R556), and the vault's pale blue glass with the sunset over it (R588).
        const float WindowGlow = 1.2f, RoseGlow = 1.5f, VaultGlow = .85f, VaultPane = .42f, LanternFlame = .055f, LanternGlow = 1.5f;
        const int LanternGlassColor = 0xFFA64A, VaultGlassColor = 0x8EBEEE;
        static readonly Vector4 LanternCore = new Vector4(7f, 4.4f, 1.9f, 1f);
        // How many times brighter than it is drawn all this glass really is beside the stone, less one. The eye sees the window as
        // drawn, but gold and marble mirror the true light: without it the polished gold had nothing bright to shine with.
        const float WindowTrue = 5f, RoseTrue = 3f, VaultTrue = 2f, LanternTrue = 2f;

        void HallGlass()
        {
            var shader = Resources.Load<Shader>("Lobby/KingdomHall/HallGlass");
            if (shader == null) return;
            Material Glass(string mesh, Texture picture, Vector4 glow, float real)
            {
                var part = castle.transform.Find(mesh);
                if (part == null || !part.TryGetComponent<Renderer>(out var r)) return null;
                var m = new Material(shader) { name = mesh };
                if (picture != null) m.SetTexture("_MainTex", picture);
                m.SetVector("_Glow", glow);
                m.SetFloat("_True", real);
                r.sharedMaterial = m;
                hallPaint.Add(m);
                return m;
            }
            Vector4 White(float power) => new Vector4(power, power, power, 1f);
            Glass("Window_Glass", Resources.Load<Texture2D>(HallSkinPath + "HK_Window"), White(WindowGlow), WindowTrue);
            Glass("Rose_Glass", Resources.Load<Texture2D>(HallSkinPath + "HK_Rose"), White(RoseGlow), RoseTrue);
            var lamp = Glass("Lantern_Glass", null, (Vector4)MenuArt.Hex(LanternGlassColor).linear * LanternGlow, LanternTrue);
            if (lamp != null)
            {
                lamp.SetFloat("_Lamp", LanternFlame);
                lamp.SetVector("_Core", LanternCore);
            }
            var vault = Glass("Vault_Glass", Resources.Load<Texture2D>("Intro/SunsetSky"), White(VaultGlow), VaultTrue);
            if (vault != null)
            {
                var pane = MenuArt.Hex(VaultGlassColor);
                pane.a = VaultPane;
                vault.SetFloat("_Sky", 1f);
                vault.SetColor("_Pane", pane);
                vault.SetVector("_SunAngles", new Vector4(HallSunAzimuth, HallSunElevation, 0f, 0f));
            }
        }

        // ---------- the light behind the gate ----------

        // The far end of the passage: a wall of evening light the party runs into, brighter as the leaves swing. What it does to
        // the hall - on the floor and the walls as far as they see it through the gap between the leaves, in the polish of the
        // floor and the gold, in the air - the shaders work out from its size (HallLight.hlsl).
        const float HallGateEndZ = -32.2f, HallGateEndHalf = 3.63f, HallGateEndHeight = 7.6f;   // hall_model.py "Gate Passage End"
        const float HallDoorHalf = 3.04f, HallDoorHeight = 7.2f, HallDoorZ = -26.05f;           // the leaves' width, height and hinges
        const float HallGatePower = 8f;                          // its light on a white surface that sees nothing else
        const int HallGateLight = 0xFFD39A;

        void HallGateEnd()
        {
            var end = castle.transform.Find("Gate_Passage_End");
            var shader = Resources.Load<Shader>("Lobby/KingdomHall/HallGlass");
            if (end == null || shader == null || !end.TryGetComponent<Renderer>(out var r)) return;
            gateLightMaterial = new Material(shader) { name = "Gate light" };   // OnDestroy destroys it
            gateLightMaterial.SetFloat("_Gate", 1f);
            r.sharedMaterial = gateLightMaterial;
        }

        void TickGateLight()
        {
            float swung = leafLeft != null ? Quaternion.Angle(leafLeft.rotation, hallLeafLeft) : 0f;
            float gap = HallDoorHalf * (1f - Mathf.Cos(Mathf.Min(swung, 90f) * Mathf.Deg2Rad)), open = Mathf.Clamp01(swung / GateOpenDegrees);
            Shader.SetGlobalVector(GateId, new Vector4(HallGateEndZ, HallGateEndHalf, HallGateEndHeight, HallDoorZ));
            Shader.SetGlobalVector(GateDoorId, new Vector4(gap, HallDoorHeight, 0f, 0f));
            Shader.SetGlobalVector(GateColorId, LightOf(HallGateLight, HallGatePower * open, open));
        }

        // ---------- what the shaders share ----------

        // The lanterns' flames on the +x side, from the stairs to the gate (hall_model.py prints them; the -x side mirrors them):
        // place, size. The niches', the two pilasters', the gate's.
        static readonly Vector4[] HallFlames =
        {
            new Vector4(7.95f, 2.60f, 9.023f, 1f), new Vector4(8.278f, 5.533f, .272f, 1.93f),
            new Vector4(8.278f, 5.533f, -16.084f, 1.93f), new Vector4(8.45f, 4.899f, -24.22f, 1.54f)
        };
        const int HallLampLight = 0xFFB05A;
        const float HallBeamStrength = 1.7f;                      // the sunbeam on a surface facing it (white, 1 = the picture's white)
        const int HallAir = 0xE4CDB4, HallSideLight = 0xFFD0A0;
        const float HallAirGlow = .42f, HallAirAMetre = .0016f;
        const float HallSideAMetre = .026f, HallSideReach = 14f; // how much the side windows' sunbeams show in the air (a metre), how far they reach before they have melted into it
        const float SideWindowHalf = .69f, SideWindowSill = 1.89f, SideWindowHead = 6.77f;
        static readonly Bounds HallWalls = new Bounds(new Vector3(0f, 8f, -4.75f), new Vector3(19f, 16f, 40.5f));
        static readonly int FlickerId = Shader.PropertyToID("_HallFlicker"), GateId = Shader.PropertyToID("_HallGate"),
                            GateDoorId = Shader.PropertyToID("_HallGateDoor"), GateColorId = Shader.PropertyToID("_HallGateColor");
        readonly Vector4[] hallFlicker = { Vector4.one, Vector4.one };

        static float Bright(Color c) => Mathf.Max(.0001f, .2126f * c.r + .7152f * c.g + .0722f * c.b);

        // A colour of light as hall_mix.py weighs it: as bright as white, times `power`.
        static Vector4 LightOf(int color, float power, float w)
        {
            var c = MenuArt.Hex(color).linear;
            c *= power / Bright(c);
            return new Vector4(c.r, c.g, c.b, w);
        }

        void HallShared(Vector3 travel)
        {
            Shader.SetGlobalVectorArray("_HallFlames", HallFlames);
            Shader.SetGlobalVectorArray(FlickerId, hallFlicker);
            Shader.SetGlobalVector("_HallLampColor", LightOf(HallLampLight, 1f, 1f));
            Shader.SetGlobalVector("_HallBoxMin", HallWalls.min);
            Shader.SetGlobalVector("_HallBoxMax", HallWalls.max);
            var air = MenuArt.Hex(HallAir).linear * HallAirGlow;
            Shader.SetGlobalVector("_HallHaze", new Vector4(air.r, air.g, air.b, HallAirAMetre));
            Shader.SetGlobalVector("_HallSunColor", LightOf(HallSunColor, 1f, HallBeamStrength));
            Shader.SetGlobalVector("_HallSunDir", new Vector4(travel.x, travel.y, travel.z, SunAngularRadius));
            Shader.SetGlobalVector("_HallWindowInfo", new Vector4(RosePatternPixels, ShaftGlassTint, 0f, 0f));
            var pattern = Resources.Load<Texture2D>("Lobby/KingdomHall/RosePattern");
            Shader.SetGlobalTexture("_HallRose", pattern != null ? pattern : Texture2D.blackTexture);
            var at = rose != null ? rose.position : new Vector3(0f, 7.8f, 15.5f);
            Shader.SetGlobalVector("_HallWindow", new Vector4(at.x, at.y, at.z, RosePatternHalf));
            // the side windows' beams in the air (the light WindowSunTravel is)
            var z = HallSideWindows;
            Shader.SetGlobalVectorArray("_HallSideZ", new[] { new Vector4(z[0], z[1], z[2], z[3]), new Vector4(z[4], z[5], z[6], z[7]) });
            Shader.SetGlobalVector("_HallSideWay", new Vector4(WindowSunTravel.y / WindowSunTravel.x, WindowSunTravel.z / WindowSunTravel.x, SideWindowX, SideWindowHalf));
            Shader.SetGlobalVector("_HallSideOpen", new Vector4(SideWindowSill, SideWindowHead, 1f / HallSideReach, 0f));
            Shader.SetGlobalVector("_HallSideColor", LightOf(HallSideLight, HallSideAMetre, 1f));
        }

        // Every frame: the flames flicker a little, each in its own time, and the gate's light grows as it opens.
        void TickHallLight(float t)
        {
            for (int i = 0; i < 8; i++)
            {
                float fast = Mathf.PerlinNoise(t * 3.1f, i * 7.3f) - .5f, slow = Mathf.PerlinNoise(t * .7f, 40f + i * 3.7f) - .5f;
                hallFlicker[i / 4][i % 4] = 1f + .16f * fast + .12f * slow;
            }
            Shader.SetGlobalVectorArray(FlickerId, hallFlicker);
            TickGateLight();
            TickReflections();
        }

        // ---------- the hall mirrored in its floor, gold and stone ----------

        // R580 (승규 "바닥에서 살짝의 광택이 나오게 해"): a picture of the hall all round from its middle, taken when the lobby
        // opens, for the gold, the stone, the board and the pieces. R1136: and one for the floor from below it, where the lobby
        // camera's own mirror image stands (the floor is drawn from above only, so it does not stand in the way): from the
        // lobby's view the floor then shows the windows, lanterns and stairs where a real mirror would, without drawing the
        // hall twice. A camera of the hall's own takes them, one side a frame: the realtime probe of R580 never drew
        // anything, for the project's quality levels have those switched off.
        const float HallReflectionIntensity = .7f, HallMirrorIntensity = 1f, HallMirrorTrue = .4f, HallMirrorsCome = .6f;
        const int HallRoomSize = 256, HallMirrorSize = 512;
        const int UnseenLayer = 1;                              // "TransparentFX": what is left out of both pictures
        static readonly Color HallUnseen = new Color(.05f, .035f, .025f);
        static readonly int RoomFromId = Shader.PropertyToID("_HallRoomFrom"), MirrorFromId = Shader.PropertyToID("_HallMirrorFrom"),
                            TrueId = Shader.PropertyToID("_HallTrue");
        RenderTexture hallRoom, hallMirror;
        Camera hallEye;
        int hallSides;                                          // how many of their twelve sides are taken
        float hallShown;                                        // 0..1: they come in softly

        static Vector3 HallRoomEye => new Vector3(0f, 1.8f, HallWalls.center.z);
        static Vector3 HallMirrorEye => new Vector3(FrontEye.x, -FrontEye.y, FrontEye.z);

        void HallReflection()
        {
            hallRoom = HallCube("Hall room", HallRoomSize);
            hallMirror = HallCube("Hall floor mirror", HallMirrorSize);
            hallEye = new GameObject("Hall Reflection Eye").AddComponent<Camera>();
            hallEye.transform.SetParent(castle.transform, false);
            hallEye.enabled = false;
            hallEye.clearFlags = CameraClearFlags.SolidColor;
            hallEye.backgroundColor = HallUnseen;
            hallEye.nearClipPlane = .05f;
            hallEye.farClipPlane = 90f;
            hallEye.cullingMask = ~((1 << UnseenLayer) | (1 << MirrorLayer));   // without the shafts and the party
            hallEye.allowMSAA = false;
#if CF_URP
            var data = hallEye.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.requiresDepthOption = CameraOverrideOption.Off;
            data.requiresColorOption = CameraOverrideOption.Off;
#endif
            hallSides = 0;
            hallShown = 0f;
            ShowReflections();
        }

        static RenderTexture HallCube(string name, int size)
        {
            var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB111110Float) ? RenderTextureFormat.RGB111110Float : RenderTextureFormat.ARGBHalf;
            var cube = new RenderTexture(size, size, 16, format)
            {
                name = name, dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear
            };
            cube.Create();
            return cube;
        }

        void ShowReflections()
        {
            Vector3 room = HallRoomEye, under = HallMirrorEye;
            Shader.SetGlobalVector(RoomFromId, new Vector4(room.x, room.y, room.z, hallSides < 6 ? 0f : 1f));
            Shader.SetGlobalVector(MirrorFromId, new Vector4(under.x, under.y, under.z, HallMirrorIntensity * hallShown));
        }

        // The room's six sides first, so that the gold in the floor's picture has something to shine with.
        void TickReflections()
        {
            if (hallRoom == null || hallMirror == null) return;
            if (hallSides < 12)
            {
                if (hallEye == null) return;
                bool ofRoom = hallSides < 6;
                if (mirrorSheet != null) mirrorSheet.layer = UnseenLayer;
                hallEye.transform.SetPositionAndRotation(ofRoom ? HallRoomEye : HallMirrorEye, Quaternion.identity);
                var cube = ofRoom ? hallRoom : hallMirror;
                Shader.SetGlobalFloat(TrueId, ofRoom ? 1f : HallMirrorTrue);
                hallEye.RenderToCubemap(cube, 1 << (hallSides % 6));
                Shader.SetGlobalFloat(TrueId, 0f);
                if (++hallSides % 6 != 0) return;
                cube.GenerateMips();
                Shader.SetGlobalTexture(ofRoom ? "_HallRoom" : "_HallMirror", cube);
                if (ofRoom) HallProbe();
                else Destroy(hallEye.gameObject);
                ShowReflections();
                return;
            }
            if (hallShown >= 1f) return;
            hallShown = Mathf.MoveTowards(hallShown, 1f, Time.unscaledDeltaTime / HallMirrorsCome);
            ShowReflections();
        }

        // For what URP's own shaders draw: the board, the armillary sphere, the pieces' shine.
        void HallProbe()
        {
            var probe = new GameObject("Hall Reflection").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(castle.transform, true);
            probe.transform.SetPositionAndRotation(HallRoomEye, Quaternion.identity);
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = hallRoom;
            probe.boxProjection = true;
            probe.size = HallWalls.size;
            probe.center = HallWalls.center - HallRoomEye;
            probe.intensity = HallReflectionIntensity;
            probe.importance = 1;
        }

        void DisposeHallPaint()
        {
            foreach (var m in hallPaint) if (m != null) Destroy(m);
            hallPaint.Clear();
            foreach (var cube in new[] { hallRoom, hallMirror })
            {
                if (cube == null) continue;
                cube.Release();
                Destroy(cube);
            }
            hallRoom = hallMirror = null;
        }
    }
}
