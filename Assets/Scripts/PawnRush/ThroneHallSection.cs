using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The audience hall, variant E: the throne stair, from JY's own concept art (2026-12-05 22:27: "컨셉아트 나왔어. 이렇게
    // 만들꺼야. 바로 제작 진행해줘. 왕과 부분에 일부러 저렇게 계단을 높고 경사지게 설치해서 싸우다가 굴러 떨어지도록
    // 설계했어"; the light, 12-06 01:42: "더 멋지고 웅장하게, 왕좌도 멀리서도 한눈에 보이도록 연출할 필요가 있어").
    // The first hall with its own art: a stone hall modelled in Blender (C:\cf-art\blender\hall\th_build.py --game 1,
    // 367k triangles in ten FBX under Resources/PawnRushThroneHall, the game's throne model among them) over colliders
    // built here from the art's own numbers (the pack's colliders.csv, the art frame + ArtZ).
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
    // (Resources missing) the colliders show as a graybox.
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class ThroneHallSection : MonoBehaviour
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
            b.In("Lights", () => Lights(b));
            if (Art(root.transform))
            {
                Unseen(hall);
                Unseen(stair);
                Unseen(platform);
            }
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

        // JY 12-06 01:42: the light comes from the great window behind the throne toward the door, the throne at a glance
        // from far. The window's light (shadows: the throne's falls down the stair), a warm key on the throne from the
        // nave, a glow before the window, low lamps down the nave.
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

        // The ten FBX (Blender's axes: turned 180 degrees about y, as the grand stair hall's model) with the game's
        // materials put on by the Blender material names. False when a part is missing.
        static bool Art(Transform root)
        {
            var models = new GameObject[Parts.Length];
            for (int i = 0; i < Parts.Length; i++)
            {
                models[i] = Resources.Load<GameObject>(ArtFolder + Parts[i]);
                if (models[i] == null)
                {
                    Debug.LogError("[왕좌 계단 홀] 모델을 불러오지 못했습니다: Resources/" + ArtFolder + Parts[i] + ".fbx (회색 상자로 보여요)");
                    return false;
                }
            }
            var pivot = new GameObject("Throne hall art").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(0f, 0f, ArtZ);
            pivot.localRotation = Quaternion.Euler(0f, 180f, 0f);
            int pieces = 0;
            for (int i = 0; i < Parts.Length; i++)
            {
                var view = Object.Instantiate(models[i], pivot, false);
                view.name = Parts[i];
                foreach (var r in view.GetComponentsInChildren<Renderer>(true))
                {
                    var slots = r.sharedMaterials;
                    for (int k = 0; k < slots.Length; k++) slots[k] = ArtMaterial(slots[k] != null ? slots[k].name : "");
                    r.sharedMaterials = slots;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    pieces++;
                }
                foreach (var c in view.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            }
            Debug.Log("[왕좌 계단 홀] 모델 " + Parts.Length + "개 파일, " + pieces + "개 조각");
            return true;
        }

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
