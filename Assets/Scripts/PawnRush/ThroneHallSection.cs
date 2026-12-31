using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // The audience hall, variant E: the throne stair, from JY's own concept art (2026-12-05 22:27: "컨셉아트 나왔어. 이렇게
    // 만들꺼야. 바로 제작 진행해줘. 왕과 부분에 일부러 저렇게 계단을 높고 경사지게 설치해서 싸우다가 굴러 떨어지도록
    // 설계했어"; the light, 12-06 01:42: "더 멋지고 웅장하게, 왕좌도 멀리서도 한눈에 보이도록 연출할 필요가 있어").
    // The first hall with its own art: a stone hall modelled in Blender (C:\cf-art\blender\hall\th_build.py --game 1,
    // 410k triangles in ten FBX under Resources/PawnRushThroneHall, the game's throne model among them) over colliders
    // built here from the art's own numbers (the pack's colliders.csv, the art frame + ArtZ).
    // Its soft light is baked into the models' vertices (th_bake.py: colour + occlusion in the vertex colours, five
    // light channels in UV sets 1 ~ 4) and drawn by its own shader (ThroneHallBaked); the sunset sun, the sky in the
    // windows, the light in the air and the grade are ThroneHallLighting's (JY 12-06 03:10 on the first Unity pictures:
    // "유니티 인게임 상에서도 훨씬 퀄리티 좋도록 해주고 아예 배경은 밤이나 노을 질 무렵으로").
    //
    // Section frame: entry (0, 0, 0) on the door's outer face, +z toward the throne.
    //   hall      22 m wide inside (x +-11), the door wall 1.5 m thick (a 12 x 8 m door), 47 m from its inner face to
    //             the end wall, the vault's crown 30 m up
    //   nave      a 6 m carpet from the door to the stair, four pairs of columns on 2.4 m plinths (x +-7.6), two
    //             knights each side on 5 m pedestals (x +-6.9)
    //   stair     17 risers of 0.306 m: 5.2 m up over 8 m - 33 degrees, as steep as the Royal Library's stair, so a
    //             fight on it sends the loser tumbling down (the steps are pictures; pawns walk one slope under the
    //             step noses). Three flights: the carpet's 7.08 m in the middle and 1.78 m each side behind 0.92 m
    //             balustrades 1.2 m high.
    //   platform  14.32 x 9.3 m at 5.2 m, its sides and back a cliff nobody climbs; the gold circle (4.6 m, 1 m behind
    //             the top step) is the finish (CrownFinish); the throne behind it
    //   window    the great window behind the throne glows: the throne reads against it from the door
    //
    // Built from code when the prefab wakes (the prefab holds the root only), like the other halls. Without its art
    // (Resources missing) the colliders show as a graybox; without the baked light (its shader missing or not for
    // this PC, models without the channels) the art shows in plain materials under the lights of before.
    [RequireComponent(typeof(PawnRushSection))]
    public sealed partial class ThroneHallSection : MonoBehaviour
    {
        public const string Id = "Final_AudienceHall_E_ThroneStair";
        public const string DisplayName = "국왕 알현실 E · 왕좌 계단";
        public const string ContentName = "Content";
        public const string ArtFolder = "PawnRushThroneHall/";
        // The art frame (Blender's, the pack's colliders.csv) starts at the door wall's inner face: ArtZ on.
        public const float ArtZ = 1.5f;
        public const float HalfWidth = 11f, Length = 47.02f, Height = 30f, DoorHalf = 6f, DoorHeight = 8f, Outer = 12.2f;
        public const float StairFoot = 29.864f, StairTop = 37.848f, Top = 5.2f, StairAngle = 33.1f;
        // The platform's collider starts where the slope ends (the art's top starts 13 cm sooner: a pawn's feet sink at
        // most 8 cm there instead of meeting an 8 cm lip; Unity pictures 12-06).
        public const float PlatformNear = StairTop, PlatformHalf = 7.16f, CircleZ = 41.32f, CircleRadius = 2.3f, ThroneZ = 45.02f;
        public const float ExitZ = ArtZ + Length + 1.5f;
        static readonly string[] Parts =
            { "TH_Floor", "TH_Carpet", "TH_Columns", "TH_Statues", "TH_Walls", "TH_Banners", "TH_EndWall", "TH_Stair", "TH_Throne", "TH_Vault" };
        static readonly float[] ColumnZ = { 13.9f, 21.1f, 28.3f, 35.5f, 42.7f };

        [SerializeField] CourseKit kit;

        void Awake()
        {
            if (transform.Find(ContentName) == null) Build();
        }

        static Vector3 At(float x, float y, float z) => new Vector3(x, y, z + ArtZ);

        void Build()
        {
            var root = new GameObject(ContentName);
            root.SetActive(false);
            root.transform.SetParent(transform, false);
            var b = new CourseBuilder(kit, root.transform);

            var hall = b.In("Hall", () => Hall(b));
            var stair = b.In("Stair", () => Stair(b));
            var platform = b.In("Platform", () => Platform(b));
            if (Art(root.transform, Parts, true, true, out bool baked))
            {
                Unseen(hall);
                Unseen(stair);
                Unseen(platform);
            }
            if (baked) ThroneHallLighting.AddTo(root);
            else b.In("Lights", () => Lights(b));
            HallParts.Ends(b, root.transform, HalfWidth, ExitZ, 10f, new[]
                { Vector3.zero, At(0f, 0f, StairFoot), At(0f, Top, CircleZ), At(0f, Top, Length) });

            var section = GetComponent<PawnRushSection>();
            if (section != null)
            {
                float x = Outer + 1f;
                section.Describe(Id, DisplayName, PawnRushSection.SlotKind.Final, Vector3.zero, new Vector3(0f, 0f, ExitZ), 0f, new[]
                {
                    new SectionBeat("1 긴 홀", new Vector3(-x, -2f, -1f), new Vector3(x, Height, ArtZ + StairFoot)),
                    new SectionBeat("2 가파른 계단", new Vector3(-x, -2f, ArtZ + StairFoot), new Vector3(x, Height, ArtZ + StairTop)),
                    new SectionBeat("3 왕좌 단", new Vector3(-x, -2f, ArtZ + StairTop), new Vector3(x, Height, ExitZ + 1f)),
                });
            }
            root.SetActive(true);
        }

        // The floor, the walls round the hall (the door's wall, the end wall), a lid at the vault, the plinths and
        // shafts of the columns, the knights' pedestals.
        void Hall(CourseBuilder b)
        {
            b.Floor("Floor", -Outer, Outer, 0f, ExitZ, 0f);
            foreach (float s in new[] { -1f, 1f })
            {
                string side = s < 0f ? "W" : "E";
                float x0 = s < 0f ? -Outer : HalfWidth, x1 = s < 0f ? -HalfWidth : Outer;
                b.Wall("Wall " + side, x0, x1, -1f, Height + 1f, 0f, ExitZ, false);
                b.Wall("Door wall " + side, s < 0f ? -Outer : DoorHalf, s < 0f ? -DoorHalf : Outer, -1f, Height + 1f, 0f, ArtZ, false);
                foreach (float z in ColumnZ)
                {
                    b.Wall($"Plinth {side} {z:0.0}", s * 7.6f - 1.2f, s * 7.6f + 1.2f, -.5f, 2.45f, ArtZ + z - 1.2f, ArtZ + z + 1.2f, false);
                    b.Cylinder($"Column {side} {z:0.0}", At(s * 7.6f, 2.45f, z), 1.6f, 20f, b.kit.wallNoClimb, true, true);
                }
                b.Wall("Pedestal " + side + " 17.6", s * 6.9f - .75f, s * 6.9f + .75f, -.5f, 5.3f, ArtZ + 17.6f - .75f, ArtZ + 17.6f + .75f, false);
                b.Wall("Pedestal " + side + " 24.8", s * 6.9f - .75f, s * 6.9f + .75f, -.5f, 5f, ArtZ + 24.8f - .75f, ArtZ + 24.8f + .75f, false);
            }
            b.Wall("Door lintel", -DoorHalf, DoorHalf, DoorHeight, Height + 1f, 0f, ArtZ, false);
            b.Wall("End wall", -Outer, Outer, -1f, Height + 1f, ArtZ + Length, ExitZ, false);
            b.Wall("Lid", -Outer, Outer, Height, Height + 1f, 0f, ExitZ, false);
        }

        // The stair: three walking slopes along the step noses (HallParts.Walk: seen as the art's steps) and the four
        // balustrades between and beside them (no climbing).
        void Stair(CourseBuilder b)
        {
            float z0 = ArtZ + StairFoot, z1 = ArtZ + StairTop;
            HallParts.Walk(b.Slope("Throne stair (steep slope) middle", -3.54f, 3.54f, z0, z1, 0f, Top, .6f, 0f, b.kit.floorChecker, true));
            HallParts.Walk(b.Slope("Throne stair (steep slope) W", -6.24f, -4.46f, z0, z1, 0f, Top, .6f, 0f, b.kit.floorChecker, true));
            HallParts.Walk(b.Slope("Throne stair (steep slope) E", 4.46f, 6.24f, z0, z1, 0f, Top, .6f, 0f, b.kit.floorChecker, true));
            var tilt = Quaternion.Euler(-StairAngle, 0f, 0f);
            foreach (float x in new[] { -6.7f, -4f, 4f, 6.7f })
                HallParts.Panel(b, $"Balustrade {x:0.0}", At(x, 3.2f, 34.02f), tilt, new Vector3(.92f, 1.2f, 9.53f), b.kit.wallNoClimb, true);
        }

        // The top (a cliff on three sides), the gold circle and its finish, the throne (hands hold it, feet climb it).
        void Platform(CourseBuilder b)
        {
            b.Wall("Platform", -PlatformHalf, PlatformHalf, HallParts.Deep, Top, ArtZ + PlatformNear, ArtZ + Length, false, true);
            HallParts.Platform(b, At(0f, Top, CircleZ), CircleRadius);
            b.Box("Throne (solid)", At(-2.3f, Top, ThroneZ - 1.6f), At(2.3f, Top + 4f, ThroneZ + 1.6f), b.kit.rankGold);
        }

        // The lights of the hall without its baked light (JY 12-06 01:42: the light comes from the great window behind
        // the throne toward the door, the throne at a glance from far): the window's light (shadows: the throne's falls
        // down the stair), a warm key on the throne from the nave, a glow before the window, low lamps down the nave.
        void Lights(CourseBuilder b)
        {
            var warm = new Color(1f, .87f, .66f);
            Spot(b, "Window light", At(0f, 19f, Length - .4f), At(0f, 0f, 26f), 84f, 46f, 320f, warm, true);
            Spot(b, "Throne key", At(0f, 17f, 27f), At(0f, Top + 2.2f, ThroneZ), 30f, 34f, 90f, new Color(1f, .86f, .64f), false);
            HallParts.Lamp(b, "Window glow", At(0f, 16f, Length - 1f), 16f, 26f).color = new Color(1f, .85f, .64f);
            for (int k = 0; k < 3; k++) HallParts.Lamp(b, "Nave lamp " + (k + 1), At(0f, 12f, 8f + 10f * k), 18f, 10f);
        }

        static Light Spot(CourseBuilder b, string name, Vector3 at, Vector3 target, float angle, float range, float intensity, Color color, bool shadows)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(b.parent, false);
            light.transform.localPosition = at;
            light.transform.localRotation = Quaternion.LookRotation(target - at, Vector3.up);
            light.type = LightType.Spot;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * .55f;
            light.range = range;
            light.intensity = intensity;
            light.color = color;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            return light;
        }

        // The colliders' own boxes go unseen under the art (the colliders stay).
        static void Unseen(Transform group)
        {
            foreach (var r in group.GetComponentsInChildren<MeshRenderer>(true))
            {
                var f = r.GetComponent<MeshFilter>();
                Object.DestroyImmediate(r);
                if (f != null) Object.DestroyImmediate(f);
            }
        }

        // What stands in the sun's way and draws its shadow. The end wall's body is seen from the sun's side through
        // its back (both sides cast); the stair, the columns, the statues, the banners and the throne cast as they
        // stand; nothing else does (the lid below keeps the sun out elsewhere). The end wall's trim and the window's
        // tracery do not: their shadow is the pattern the hall's shader reads from the window's mask, soft by the
        // distance (ThroneHallBaked.shader), and a second, hard copy from the shadow map would cut it.
        static readonly string[] CastNone = { "SM_StairCarpet", "SM_StairGold" };
        static readonly string[] CastBoth = { "SM_EndBody", "SM_Banners" };
        static readonly string[] CastOne = { "SM_Stair", "SM_Columns", "SM_Pedestals", "SM_Knight_", "SM_Throne", "TH_Throne" };

        static ShadowCastingMode Casts(string piece)
        {
            foreach (var s in CastNone) if (piece.StartsWith(s, System.StringComparison.Ordinal)) return ShadowCastingMode.Off;
            foreach (var s in CastBoth) if (piece.StartsWith(s, System.StringComparison.Ordinal)) return ShadowCastingMode.TwoSided;
            foreach (var s in CastOne) if (piece.StartsWith(s, System.StringComparison.Ordinal)) return ShadowCastingMode.On;
            return ShadowCastingMode.Off;
        }

        // The ten FBX (Blender's axes: turned 180 degrees about y, as the grand stair hall's model) with the game's
        // materials put on by the Blender material names. False when a part is missing. baked: the models carry their
        // light and the hall's shader runs here. R1215: ThroneRoomSection's halls stand in this hall's walls on floors of
        // their own, so they take only the parts they need, without the floor's bed.
        internal static bool Art(Transform root, string[] parts, bool shell, bool bed, out bool baked)
        {
            baked = false;
            var models = new GameObject[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                models[i] = Resources.Load<GameObject>(ArtFolder + parts[i]);
                if (models[i] == null)
                {
                    Debug.LogError("[왕좌 계단 홀] 모델을 불러오지 못했습니다: Resources/" + ArtFolder + parts[i] + ".fbx (회색 상자로 보여요)");
                    return false;
                }
            }
            baked = BakedShader() != null && HasBakedLight(models[0]);
            var pivot = new GameObject("Throne hall art").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(0f, 0f, ArtZ);
            pivot.localRotation = Quaternion.Euler(0f, 180f, 0f);
            int pieces = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                var view = Object.Instantiate(models[i], pivot, false);
                view.name = parts[i];
                foreach (var r in view.GetComponentsInChildren<Renderer>(true))
                {
                    var slots = r.sharedMaterials;
                    for (int k = 0; k < slots.Length; k++)
                    {
                        string name = slots[k] != null ? slots[k].name : "";
                        slots[k] = baked ? BakedMaterial(name) : ArtMaterial(name);
                    }
                    r.sharedMaterials = slots;
                    r.shadowCastingMode = baked ? Casts(r.name) : ShadowCastingMode.On;
                    if (baked)
                    {
                        // the light is in the vertices: no light probes; the reflections are the hall's own probe
                        r.lightProbeUsage = LightProbeUsage.Off;
                    }
                    pieces++;
                }
                foreach (var c in view.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            }
            if (baked && shell) Shell(root, bed);
            if (baked)
            {
                // (whatever the model holds, the hall must stand)
                try { CrownRing(root, pivot); }
                catch (System.Exception e) { Debug.LogException(e); }
            }
            Debug.Log("[왕좌 계단 홀] 모델 " + parts.Length + "개 파일, " + pieces + "개 조각" + (baked ? ", 구운 빛" : ", 구운 빛 없음(기본 재질)"));
            return true;
        }

        // ------------------------------------------------------------------ the baked hall

        /// <summary>The hall's material for one of Blender's material names, over its baked light or plain.</summary>
        internal static Material Look(string name, bool baked) => baked ? BakedMaterial(name) : ArtMaterial(name);

        static Shader bakedShader;
        static bool bakedLooked;
        static Material bakedStone, bakedGold, bakedMarble, bakedCloth, bakedStatue, bakedThrone;
        static Mesh lidMesh, skyWallMesh, bedMesh;
        /// <summary>The sky in the great window's pane, in the skylight and outside the side windows (ThroneHallLighting
        /// places the sunset in them); null without the sky's shader or picture.</summary>
        internal static Material EndSky, TopSky, SideSky;

        // The hall's own shader over its baked light, or null (missing, or this PC cannot run it).
        static Shader BakedShader()
        {
            if (bakedLooked) return bakedShader;
            bakedLooked = true;
            var shader = Resources.Load<Shader>(ArtFolder + "ThroneHallBaked");
            bakedShader = shader != null && shader.isSupported ? shader : null;
            if (bakedShader == null)
                Debug.LogWarning("[왕좌 계단 홀] 구운 빛 셰이더(Resources/" + ArtFolder + "ThroneHallBaked)를 쓸 수 없어 기본 재질로 보여요");
            return bakedShader;
        }

        // The bake's channels are in the vertex colours and UV sets 1 ~ 4.
        static bool HasBakedLight(GameObject model)
        {
            var filter = model.GetComponentInChildren<MeshFilter>(true);
            var mesh = filter != null ? filter.sharedMesh : null;
            bool has = mesh != null && mesh.HasVertexAttribute(VertexAttribute.Color) && mesh.HasVertexAttribute(VertexAttribute.TexCoord4);
            if (!has) Debug.LogWarning("[왕좌 계단 홀] 모델에 구운 빛(버텍스 색, UV 1~4)이 없어 기본 재질로 보여요");
            return has;
        }

        // The colour of every piece is in its vertices, so the materials are few: stone (walls, columns, joints), gold,
        // the floor's marble, cloth (carpet, banners), the knights, the throne in its own textures. Stone, gold and
        // cloth take one of the game's surface sets (Resources/Gfx/Sets: grain, relief, wear), the ones JY rolled back
        // for the game and allowed on this map (12-06 04:00); without the set (deleted with the rollback's second
        // step) they stay plain.
        static Material BakedMaterial(string name)
        {
            if (name.StartsWith("MAT_Gold")) return bakedGold ??= Surface("Throne hall gold", .66f, .85f, .05f, "brass", .3f, .28f, .6f);
            if (name.StartsWith("MAT_Marble")) return bakedMarble ??= Surface("Throne hall marble", .8f, 0f, .08f);
            if (name.StartsWith("MAT_Carpet") || name.StartsWith("MAT_Red")) return bakedCloth ??= Cloth();
            if (name.StartsWith("MAT_WhitePiece") || name.StartsWith("MAT_BlackPiece")) return bakedStatue ??= Surface("Throne hall statue", .5f, 0f, 0f);
            if (name.StartsWith("MAT_EndGlass")) return (EndSky ??= SkyMaterial("Throne hall window sky", CullMode.Off)) ?? ArtMaterial(name);
            if (name.StartsWith("MAT_TopGlass")) return (TopSky ??= SkyMaterial("Throne hall skylight sky", CullMode.Off)) ?? ArtMaterial(name);
            if (name.StartsWith("MAT_Throne")) return bakedThrone ??= BakedThrone();
            return bakedStone ??= Surface("Throne hall stone", .22f, 0f, .14f, "limestone", 2.4f, .8f, .22f);   // MAT_WallBlock, MAT_Stone, MAT_ColumnStone, MAT_Mortar
        }

        static Material Surface(string name, float smoothness, float metallic, float tone, string set = null, float tile = 1f, float rough = .5f, float strength = 1f)
        {
            var m = new Material(BakedShader()) { name = name };
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Tone", tone);
            if (set == null) return m;
            var mask = Resources.Load<Texture2D>("Gfx/Sets/" + set + "_mask");
            var normal = Resources.Load<Texture2D>("Gfx/Sets/" + set + "_normal");
            if (mask == null || normal == null) return m;
            m.SetTexture("_DetailMask", mask);
            m.SetTexture("_DetailNormal", normal);
            m.SetFloat("_DetailTile", tile);
            m.SetFloat("_DetailRough", rough);
            m.SetFloat("_Detail", strength);
            m.EnableKeyword("_TH_DETAIL");
            return m;
        }

        // Carpet and banners: the modelled red is nearly pure (2 % green), so in shade it left the screen's colours
        // (81/0/2, one flat value) and in the window's sun it went orange (Unity pictures 12-06): a little white in
        // it (the vertex colour's share under 1), a little less green and blue than that gives, broad value patches.
        static Material Cloth()
        {
            var m = Surface("Throne hall cloth", .1f, 0f, .24f, "canvas", .2f, .9f, 1f);
            m.SetFloat("_VertexTint", .98f);
            m.SetColor("_BaseColor", new Color(1f, .9f, .92f));
            return m;
        }

        // The throne keeps its own textures (the vertex colours stay out of its colour): smoothness = the mask's alpha
        // x .55, velvet and carved gold without a mirror's glint (Unity pictures 12-06).
        static Material BakedThrone()
        {
            var m = Surface("Throne hall throne", .55f, 1f, 0f);
            m.SetFloat("_VertexTint", 0f);
            m.SetColor("_BaseColor", new Color(1f, .93f, .82f));   // its gold deeper, off lemon (Unity pictures 12-06)
            var albedo = Resources.Load<Texture2D>(ArtFolder + "Throne_Albedo");
            if (albedo == null) Debug.LogError("[왕좌 계단 홀] 왕좌 텍스처를 불러오지 못했습니다: Resources/" + ArtFolder + "Throne_Albedo.png");
            else m.SetTexture("_MainTex", albedo);
            var mask = Resources.Load<Texture2D>(ArtFolder + "Throne_MetalSmooth");
            if (mask != null) m.SetTexture("_MaskTex", mask);
            var normal = Resources.Load<Texture2D>(ArtFolder + "Throne_Normal");
            if (normal != null) m.SetTexture("_BumpMap", normal);
            var occlusion = Resources.Load<Texture2D>(ArtFolder + "Throne_Occlusion");
            if (occlusion != null) m.SetTexture("_OcclusionMap", occlusion);
            m.EnableKeyword("_TH_MAPS");
            return m;
        }

        // A piece of sky (ThroneHallSky: the intro's sunset by the way the camera looks), or null.
        static Material SkyMaterial(string name, CullMode cull)
        {
            var shader = Resources.Load<Shader>(ArtFolder + "ThroneHallSky");
            var picture = Resources.Load<Texture2D>("Intro/SunsetSky");
            if (shader == null || !shader.isSupported || picture == null) return null;
            var m = new Material(shader) { name = name, mainTexture = picture };
            m.SetFloat("_Cull", (float)cull);
            return m;
        }

        // What the models leave open. To the sun: an unseen lid, side walls and door wall that only cast shadows (in
        // the walls' outer faces and just under the end wall's top, so they close on the end wall; the door wall with
        // its opening left out: the round's own sun, while the camera is still outside, comes in by the door alone),
        // so the hall's sun comes in by the great window alone, as it was baked. To the eye: a wall of sky outside each row of side windows (the round's
        // own sky is the morning's), seen from inside only.
        static void Shell(Transform root, bool bed)
        {
            const float y0 = -1f, y1 = Height + .95f, z0 = 0f, z1 = ExitZ + .2f, zd = .05f;
            if (lidMesh == null)
            {
                float x = Outer - .05f;
                lidMesh = Quads("Throne hall sun lid", true,
                    new Vector3(-x, y1, z0), new Vector3(-x, y1, z1), new Vector3(x, y1, z1), new Vector3(x, y1, z0),
                    new Vector3(-x, y0, z0), new Vector3(-x, y1, z0), new Vector3(-x, y1, z1), new Vector3(-x, y0, z1),
                    new Vector3(x, y0, z0), new Vector3(x, y0, z1), new Vector3(x, y1, z1), new Vector3(x, y1, z0),
                    // the door wall: left of the door, right of it, over it
                    new Vector3(-x, y0, zd), new Vector3(-x, y1, zd), new Vector3(-DoorHalf, y1, zd), new Vector3(-DoorHalf, y0, zd),
                    new Vector3(DoorHalf, y0, zd), new Vector3(DoorHalf, y1, zd), new Vector3(x, y1, zd), new Vector3(x, y0, zd),
                    new Vector3(-DoorHalf, DoorHeight, zd), new Vector3(-DoorHalf, y1, zd), new Vector3(DoorHalf, y1, zd), new Vector3(DoorHalf, DoorHeight, zd));
            }
            Piece(root, "Sun lid (shadows only)", lidMesh, BakedMaterial("MAT_Stone"), ShadowCastingMode.ShadowsOnly);
            // R1217: the floor's slabs stand 8 mm apart on nothing and end 1.6 cm short of the door wall and the doorway's
            // sides: the sky showed as a bright line along the wall's foot, and in a joint the camera stood over. A dark bed
            // inside the slabs, seen in the joints only.
            if (bed && bedMesh == null)
            {
                const float y = -.02f, z = -.05f;
                bedMesh = Quads("Throne hall floor bed", false, new Vector3(-Outer, y, z), new Vector3(-Outer, y, ExitZ), new Vector3(Outer, y, ExitZ), new Vector3(Outer, y, z));
                var tone = new Color(.42f, .38f, .33f, .4f);            // the stone's, in little light (ThroneHallBaked)
                bedMesh.colors = new[] { tone, tone, tone, tone };
            }
            if (bed) Piece(root, "Floor bed", bedMesh, BakedMaterial("MAT_Stone"), ShadowCastingMode.Off);
            SideSky ??= SkyMaterial("Throne hall side sky", CullMode.Back);
            if (SideSky == null) return;
            if (skyWallMesh == null)
            {
                float x = Outer + .5f;
                skyWallMesh = Quads("Throne hall sky walls", false,
                    new Vector3(-x, y0, z0), new Vector3(-x, y1, z0), new Vector3(-x, y1, z1), new Vector3(-x, y0, z1),
                    new Vector3(x, y0, z0), new Vector3(x, y0, z1), new Vector3(x, y1, z1), new Vector3(x, y1, z0));
            }
            Piece(root, "Sky outside the side windows", skyWallMesh, SideSky, ShadowCastingMode.Off);
        }

        // Quads by four corners each, the front where the corners run clockwise; both: a back for each too.
        static Mesh Quads(string name, bool both, params Vector3[] corners)
        {
            var points = new List<Vector3>();
            var triangles = new List<int>();
            for (int q = 0; q + 3 < corners.Length; q += 4)
                for (int side = 0; side < (both ? 2 : 1); side++)
                {
                    int k = points.Count;
                    for (int i = 0; i < 4; i++) points.Add(corners[q + i]);
                    triangles.AddRange(side == 0 ? new[] { k, k + 1, k + 2, k, k + 2, k + 3 } : new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
                }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static MeshRenderer Piece(Transform root, string name, Mesh mesh, Material material, ShadowCastingMode cast)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = cast;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }

        // ------------------------------------------------------------------ the plain hall (no baked light)

        static Material palace, stone, mortar, brass, marbleLight, marbleDark, carpet, banner, whitePiece, blackPiece, endGlass, topGlass, throne;

        // Stone in the palace limestone (PR_PalaceStone: world space, no UVs), the joints a darker copy of it; gold a
        // muted brass; the glass glows (the bloom takes it); the throne in its own textures.
        static Material ArtMaterial(string name)
        {
            if (name.StartsWith("MAT_Mortar")) return mortar ??= Mortar();
            if (name.StartsWith("MAT_Gold")) return brass ??= PieceFigure.Lit(new Color(.8f, .68f, .46f), .62f, .9f);
            if (name.StartsWith("MAT_MarbleA")) return marbleLight ??= PieceFigure.Lit(PieceFigure.Hex(0xE6DCCB), .78f);
            if (name.StartsWith("MAT_MarbleB")) return marbleDark ??= PieceFigure.Lit(PieceFigure.Hex(0xA9A397), .78f);
            if (name.StartsWith("MAT_Carpet")) return carpet ??= PieceFigure.Lit(PieceFigure.Hex(0xA8232B), .12f);
            if (name.StartsWith("MAT_Red")) return banner ??= PieceFigure.Lit(PieceFigure.Hex(0xB3212F), .15f);
            if (name.StartsWith("MAT_WhitePiece")) return whitePiece ??= PieceFigure.Lit(PieceFigure.Hex(0xF3F0EA), .45f);
            if (name.StartsWith("MAT_BlackPiece")) return blackPiece ??= PieceFigure.Lit(PieceFigure.Hex(0x4A4950), .45f);
            if (name.StartsWith("MAT_EndGlass")) return endGlass ??= Glow("Throne hall end glass", PieceFigure.Hex(0xFFE2B4), 2.6f);
            if (name.StartsWith("MAT_TopGlass")) return topGlass ??= Glow("Throne hall skylight", PieceFigure.Hex(0xFFF0D4), 2f);
            if (name.StartsWith("MAT_Throne")) return throne ??= Throne();
            return stone ??= Stone();     // MAT_WallBlock, MAT_Stone, MAT_ColumnStone
        }

        static Material Palace()
        {
            if (palace != null) return palace;
            palace = Resources.Load<Material>("PR_PalaceStone");
            if (palace == null)
            {
                Debug.LogError("[왕좌 계단 홀] 돌 재질(Resources/PR_PalaceStone.mat)을 불러오지 못했습니다");
                palace = PieceFigure.Lit(PieceFigure.Hex(0xE4D6BD), .3f);
            }
            return palace;
        }

        // The palace limestone with its veins a third as strong: the concept's stone is plain blocks, not marble.
        static Material Stone()
        {
            var m = new Material(Palace()) { name = "Throne hall stone" };
            if (m.HasProperty("_VeinColor") && m.HasProperty("_BaseColor"))
                m.SetColor("_VeinColor", Color.Lerp(m.GetColor("_BaseColor"), m.GetColor("_VeinColor"), .35f));
            return m;
        }

        static Material Mortar()
        {
            var m = new Material(Palace()) { name = "Throne hall joints" };
            m.SetColor("_BaseColor", new Color(.79f, .725f, .63f));
            m.SetColor("_ShadeColor", new Color(.64f, .56f, .46f));
            m.SetColor("_VeinColor", new Color(.74f, .67f, .57f));
            return m;
        }

        static Material Glow(string name, Color color, float strength)
        {
            var m = new Material(PieceFigure.Lit(color, .9f)) { name = name };
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * strength);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }

        static Material Throne()
        {
            var albedo = Resources.Load<Texture2D>(ArtFolder + "Throne_Albedo");
            if (albedo == null) Debug.LogError("[왕좌 계단 홀] 왕좌 텍스처를 불러오지 못했습니다: Resources/" + ArtFolder + "Throne_Albedo.png");
            // smoothness = the mask's alpha x .55: velvet and carved gold without a mirror's glint (Unity pictures 12-06)
            var m = new Material(PieceFigure.Lit(Color.white, .55f, 1f)) { name = "Throne hall throne", mainTexture = albedo };
            var mask = Resources.Load<Texture2D>(ArtFolder + "Throne_MetalSmooth");
            if (mask != null)
            {
                m.SetTexture("_MetallicGlossMap", mask);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            var normal = Resources.Load<Texture2D>(ArtFolder + "Throne_Normal");
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            var occlusion = Resources.Load<Texture2D>(ArtFolder + "Throne_Occlusion");
            if (occlusion != null)
            {
                m.SetTexture("_OcclusionMap", occlusion);
                m.SetFloat("_OcclusionStrength", 1f);
                m.EnableKeyword("_OCCLUSIONMAP");
            }
            return m;
        }
    }
}
