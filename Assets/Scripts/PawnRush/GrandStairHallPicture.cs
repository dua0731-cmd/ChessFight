using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // JY (2026-12-27: "최대한 그 퀄리티 그대로", "천장이랑 맵 디자인 같은 것들도 지금이 기준이니까 그거 그대로 유니티에 넣어서 맞춰"):
    // the grand stair hall as in the approved picture - its glass roof and dome, chess statues, star floor, banners, walnut
    // rails - as one still model with its light baked in (Resources/PawnRushGrandStairHall/Look3, made by
    // ArtSource/PawnRush/GrandStairHall/look3).
    //
    // Pictures only. What the hall was drawn with before stays in place and keeps its colliders; it is only not drawn
    // (forceRenderingOff, so nothing that looks at Renderer.enabled or activeInHierarchy sees a change). Everything that
    // moves, breaks, glows or marks the way is drawn by the game as before.
    public static class GrandStairHallPicture
    {
        /// <summary>Off: the hall as it looked before.</summary>
        public static bool On = true;
        public const string ModelPath = "PawnRushGrandStairHall/Look3/Hall3", ShadePath = "PawnRushGrandStairHall/Look3/Hall3_Shade", NeighbourPath = "PawnRushGrandStairHall/Look3/Hall3_Neighbour";
        public const string ViewName = "Hall picture (JY look 3)";

        // The reception (R1191: the balustrade before the queen's statue, the arcade and ribs of the round climb, the crystal bridge) as part
        // of the picture: the same stone and gold under the same baked light (R1203, ArtSource/PawnRush/GrandStairHall/regalia). It stands in
        // for the landing's plain wall and podium and for the bare face of the dais's drum, which HallPictureImporter keeps apart by this name.
        /// <summary>Off: the picture as it came, without anything of the reception.</summary>
        public static bool Reception = true;
        public const string ReceptionPath = "PawnRushGrandStairHall/Look3/Hall3_Regalia", ReceptionName = "Reception (R1203)";
        public const string HallName = "Hall3", PlainName = "Without the reception";
        const float NearFor = 22f;                                                          // how far off the balustrade is drawn fine (m)

        // the middle of each room its reflections were taken in, and the room's box (look3/rooms.json)
        static readonly Vector3[] RoomAt = { new Vector3(0, 2.2f, 4), new Vector3(0, 6.4f, 26), new Vector3(0, 10.4f, 50), new Vector3(0, 10.8f, 71), new Vector3(0, 17.6f, 92), new Vector3(0, 17.6f, 121), new Vector3(0, 17.4f, 143) };
        static readonly Vector3[] RoomLow = { new Vector3(-34, -4, -14), new Vector3(-34, -4, -14), new Vector3(-34, -4, -14), new Vector3(-32, -4, 20), new Vector3(-32, 4, 40), new Vector3(-20, 7, 62), new Vector3(-6.6f, 15, 129) };
        static readonly Vector3[] RoomHigh = { new Vector3(34, 38, 62), new Vector3(34, 38, 70), new Vector3(34, 40, 122), new Vector3(32, 42, 123), new Vector3(32, 44, 123), new Vector3(20, 38, 130), new Vector3(6.6f, 25.5f, 158) };
        static readonly float[] RoomFloor = { -4f, -4f, 8f, 8f, 16f, 16f, 16f };          // where things stand: the foyer and the stair, the landing, the dais and the gallery

        // what the model holds: whole branches, and single pieces by the start of their name
        static readonly string[] Branches = { "Grand stair hall v15", "Course architecture", "Content/Hall ceiling (R1177)", "Content/Carpet border", "Content/B2_CentralLanding/Queen statue v52 model" };
        static readonly string[] Pieces =
        {
            "Hall floor (respawn)", "Spiral foot", "Wind vent ledge ", "Wind vent console ", "Gold fillet", "Ceiling mount",
            "Hammer_Hanger", "Hammer_Beam", "Hammer_Col", "Hammer beam", "Hammer column",
            "Rolling hole",                                                                 // now a grating in a gilt frame, like the drain's; the glow before a roll is the game's
        };
        static readonly string[] Drawn = { "Hub chandelier sway" };                         // swings: the game's own

        // Lamps that stand still: what they give is baked into the picture. Left on, they lit it twice (orange spots on the floor).
        static readonly string[] Lamps = { "Lantern light", "Bulb light", "Hub chandelier glow", "입구 candle light", "입구 lantern light", "현관 옆벽 candle light", "현관 옆벽 lantern light" };

        // ------------------------------------------------------------------ the light on whoever runs through it

        /// <summary>The picture's exposure (its scene was photographed .36 stops down).</summary>
        const float Exposure = .78f;
        /// <summary>The picture's soft light on residents only, from behind the race camera: its way and strength.</summary>
        public static readonly Vector3 SunWay = new Vector3(-.441f, -.792f, -.421f);
        static readonly Vector3 FillWay = new Vector3(.10f, -.50f, .86f);
        static readonly Color FillColour = new Color(1f, .955f, .89f);
        public static float Fill = .60f, Around = 1f;

        /// <summary>Where the hall's light is whole, in its own frame. It fits nothing but the hall (a neighbour in it is washed
        /// out), so it goes over the last metres before the exit, as the court's comes (SectionCourtLight.Door), and soon
        /// outside the entrance.</summary>
        public static readonly Bounds Lit = new Bounds(new Vector3(0f, 20f, 68.15f), new Vector3(72f, 52f, 160.3f));
        const float Fade = 10f;

        // The doorways (GrandStairHallBuilder.Entry, Exit), and from where to where along the hall the new picture is shown. Farther off the hall
        // looks as it did before, which is hardly at all: its new roof stood up behind the yard before it. The change is made close before the
        // yard's own wall, which hides the hall and its roof there, and behind the doors of the room after it.
        // What shades the residents (ShadeFrom) waits until the camera is in the hall: the sun lays its shadow far out on the yard.
        static readonly Vector2 Doorways = new Vector2(-12f, 158.3f), Within = new Vector2(-36f, 192f);
        const float ShadeFrom = -13f;

        /// <summary>How far before the way in the picture reaches, on either side of it (m): its south wall, the windows in it and the sky
        /// behind them (to z -15.1). What stands before the hall ends there (SectionPassage).</summary>
        public const float Before = 3.15f;

        /// <summary>The grade and the light of the hall: the picture's own, nothing of the game's day halls under it.</summary>
        public static GameCourses.Look Look()
        {
            look = new GameCourses.Look
            {
                Name = "Grand stair hall (picture)", Whole = true, BlendMetres = Fade, Exposure = 0f,
                Vignette = 0f, ShaftIntensity = 0f, ShaftDensity = 0f, SunWay = SunWay, Indoor = 0f, RoomLight = RoomLight,
            };
            Light(look);
            return look;
        }

        static GameCourses.Look look;

        // The baked sun's own strength (10.5 / pi) at the picture's exposure, for whoever runs through it, as the hall's light is set now.
        static void Light(GameCourses.Look to)
        {
            to.Contrast = GrandStairHallLight.Contrast; to.Saturation = GrandStairHallLight.Saturation;
            to.BloomIntensity = GrandStairHallLight.Bloom; to.BloomThreshold = GrandStairHallLight.BloomFrom; to.BloomScatter = GrandStairHallLight.BloomWidth;
            Color sun = GrandStairHallLight.Residents;
            to.SunColour = new Color(sun.r, sun.g, sun.b); to.SunStrength = 3.342f * Exposure * sun.a;
        }

        /// <summary>The hall's light was set anew while it is shown (a tool): the grade, the sun and the reflections of whoever is in it.</summary>
        public static void Relight()
        {
            GrandStairHallLight.Tell();
            if (look != null) { Light(look); GameCourses.Refresh(); }
            foreach (var rooms in Object.FindObjectsByType<Look3Rooms>(FindObjectsSortMode.None))
                foreach (var probe in rooms.GetComponentsInChildren<ReflectionProbe>(true)) probe.intensity = Exposure * GrandStairHallLight.Gain;
        }

        /// <summary>The light of the room round a point of the section: what the sky, the lamps, the sunlit stone and every
        /// bounce give, taken from the same round pictures the reflections come from (look3/roomlight.py).</summary>
        public static SphericalHarmonicsL2 RoomLight(Vector3 at)
        {
            int a = 0;
            while (a + 1 < RoomAt.Length && at.z > RoomAt[a + 1].z) a++;
            int b = Mathf.Min(a + 1, RoomAt.Length - 1);
            float w = b > a ? Mathf.Clamp01((at.z - RoomAt[a].z) / (RoomAt[b].z - RoomAt[a].z)) : 0f;
            var light = new SphericalHarmonicsL2();
            for (int c = 0; c < 3; c++) for (int k = 0; k < 9; k++) light[c, k] = Mathf.Lerp(RoomGives[a, k * 3 + c], RoomGives[b, k * 3 + c], w) * Exposure * Around * GrandStairHallLight.Rooms[c];
            light.AddDirectionalLight(-FillWay.normalized, FillColour, Fill * GrandStairHallLight.Fill);
            return light;
        }

        static readonly float[,] RoomGives =
        {
            { 1.0185f, 0.9475f, 0.9232f, 0.1310f, 0.1504f, 0.1893f, -0.1332f, -0.1405f, -0.1321f, -0.1213f, -0.1077f, -0.0935f, -0.0034f, 0.0014f, 0.0074f, 0.0437f, 0.0547f, 0.0694f, 0.0102f, 0.0099f, 0.0110f, 0.0425f, 0.0363f, 0.0277f, -0.0328f, -0.0498f, -0.0770f },
            { 0.9521f, 0.7988f, 0.7992f, 0.2512f, 0.4288f, 0.4542f, -0.1152f, -0.1253f, -0.1178f, -0.1124f, -0.0945f, -0.0862f, 0.0421f, 0.0291f, 0.0278f, 0.0103f, 0.0144f, 0.0136f, -0.0042f, 0.0005f, -0.0012f, 0.0448f, 0.0438f, 0.0401f, -0.0095f, 0.0141f, -0.0077f },
            { 0.9617f, 0.8427f, 0.8475f, 0.1858f, 0.3404f, 0.3716f, -0.1106f, -0.0478f, -0.0461f, -0.0265f, -0.0167f, -0.0133f, -0.0188f, -0.0262f, -0.0257f, -0.0101f, -0.0769f, -0.0756f, -0.0001f, 0.0097f, 0.0071f, 0.0724f, 0.0636f, 0.0591f, -0.0556f, -0.0299f, -0.0471f },
            { 0.7720f, 0.7239f, 0.7200f, 0.3087f, 0.3463f, 0.3928f, -0.1540f, -0.1484f, -0.1436f, -0.0385f, -0.0278f, -0.0194f, 0.0058f, 0.0039f, 0.0037f, -0.0143f, -0.0112f, -0.0147f, -0.0045f, -0.0057f, -0.0093f, 0.0133f, 0.0136f, 0.0138f, -0.0423f, -0.0474f, -0.0647f },
            { 1.0876f, 1.0622f, 1.0853f, 0.0713f, 0.1049f, 0.1593f, -0.0478f, -0.0357f, -0.0209f, -0.0129f, -0.0086f, -0.0034f, -0.0372f, -0.0365f, -0.0363f, 0.0488f, 0.0511f, 0.0573f, -0.0043f, -0.0070f, -0.0120f, 0.0617f, 0.0578f, 0.0517f, -0.0467f, -0.0519f, -0.0662f },
            { 0.7494f, 0.7063f, 0.7033f, 0.2365f, 0.2544f, 0.2949f, -0.1008f, -0.1079f, -0.1132f, -0.0323f, -0.0264f, -0.0218f, -0.0262f, -0.0250f, -0.0238f, -0.1213f, -0.1378f, -0.1534f, -0.0066f, -0.0082f, -0.0134f, 0.0489f, 0.0460f, 0.0408f, -0.0689f, -0.0785f, -0.0953f },
            { 1.0283f, 0.9944f, 1.0009f, 0.1755f, 0.2033f, 0.2516f, 0.0825f, 0.0992f, 0.1229f, -0.0862f, -0.0723f, -0.0589f, 0.0186f, 0.0168f, 0.0162f, -0.0438f, -0.0341f, -0.0197f, 0.0159f, 0.0143f, 0.0090f, 0.0211f, 0.0189f, 0.0160f, -0.0673f, -0.0766f, -0.0957f },
        };

        // ------------------------------------------------------------------ putting it on

        public static Transform Dress(GrandStairHall hall)
        {
            var old = hall.transform.Find(ViewName);
            if (old != null) { Show(hall, Wanted); return old; }
            var model = Resources.Load<GameObject>(ModelPath);
            if (model == null) { Debug.LogError("[대계단 홀] 새 그림 모델(Resources/" + ModelPath + ")을 불러오지 못했습니다. 예전 모습으로 둡니다."); return null; }
            var view = Object.Instantiate(model, hall.transform, false);
            view.name = ViewName;
            var reception = Resources.Load<GameObject>(ReceptionPath);
            if (reception == null) Debug.LogError("[대계단 홀] 손님맞이 단장 그림(Resources/" + ReceptionPath + ")을 불러오지 못했습니다. 단장 없이 그립니다.");
            else
            {
                var still = Object.Instantiate(reception, view.transform, false);
                still.name = ReceptionName;
                Levels(still.transform);
            }
            GrandStairHallLight.Tell();
            var rooms = view.AddComponent<Look3Rooms>();
            rooms.At = RoomAt; rooms.Low = RoomLow; rooms.High = RoomHigh; rooms.Floor = RoomFloor;
            rooms.Tell();
#if CF_URP
            view.AddComponent<Look3Mirror>();
            var neighbour = Resources.Load<Material>(NeighbourPath);
            if (neighbour != null) view.AddComponent<Look3Ends>().Set(hall.transform, Doorways, neighbour);
#endif
            view.AddComponent<Look3Contact>();
            Probes(view.transform);
            // what keeps the sun off the residents, in place of the real shapes
            var shade = Resources.Load<GameObject>(ShadePath);
            if (shade != null) Object.Instantiate(shade, view.transform, false).name = "Shade";
            hall.gameObject.AddComponent<Follow>().hall = hall;
            Show(hall, Wanted);
            return view.transform;
        }

        static bool Wanted => On && GameGfx.Upgrade;
        static bool showing;                                                                // the new picture is on now

        // ------------------------------------------------------------------ what swings, rolls and falls

        // The rooms' own pictures as reflection probes, for residents and everything the game draws itself: a slab of the hall
        // each, from half way to the room before to half way to the next.
        static void Probes(Transform view)
        {
            Material any = null;
            foreach (var r in view.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials) if (any == null && m != null && m.HasProperty("_Room0") && m.GetTexture("_Room0") != null) any = m;
            if (any == null) { Debug.LogError("[대계단 홀] 방 반사 그림(Hall3_Room)을 찾지 못했습니다. 움직이는 물건은 하늘만 비춥니다."); return; }
            for (int k = 0; k < RoomAt.Length; k++)
            {
                float z0 = k > 0 ? (RoomAt[k - 1].z + RoomAt[k].z) * .5f : RoomLow[k].z, z1 = k + 1 < RoomAt.Length ? (RoomAt[k].z + RoomAt[k + 1].z) * .5f : RoomHigh[k].z;
                Vector3 low = RoomLow[k], high = RoomHigh[k];
                low.z = z0; high.z = z1;
                low.y = Mathf.Max(low.y, RoomFloor[k] - (k == 2 ? 4f : 1f));               // the last of the stair still belongs to the landing's room
                var go = new GameObject("Room probe " + k);
                go.transform.SetParent(view, false);
                go.transform.localPosition = RoomAt[k];
                var probe = go.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Custom;
                probe.customBakedTexture = any.GetTexture("_Room" + k);
                probe.hdr = true;
                probe.boxProjection = true;
                probe.intensity = Exposure * GrandStairHallLight.Gain;
                probe.importance = GameProbes.OwnImportance + 1;
                probe.blendDistance = 2f;
                probe.center = (low + high) * .5f - RoomAt[k];
                probe.size = high - low;
                GameProbes.Own(probe);
            }
        }

        // The balustrade fine near by and plain from afar, as the game's own (Course01v4Builder.TwoLevels): its flowers would glitter.
        static void Levels(Transform still)
        {
            Transform near = still.Find("landing near"), far = still.Find("landing far");
            if (near == null || far == null) { Debug.LogError("[대계단 홀] 단장 그림에 층계참 난간벽(landing near, landing far)이 없습니다."); return; }
            var drawn = near.GetComponent<Renderer>();
            var size = drawn.bounds.size;
            var group = still.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[]
            {
                new LOD(Mathf.Clamp(Mathf.Max(size.x, Mathf.Max(size.y, size.z)) * .866f / NearFor, .01f, .95f), new[] { drawn }),
                new LOD(0f, new[] { far.GetComponent<Renderer>() }),
            });
            group.RecalculateBounds();
        }

        // JY (2026-12-28: "성한님이 추가적으로 더 꾸미셨어. 근데 그 오브젝트들은 매테리얼이 아직까지 우리가 만들었던 최종 그래픽 그거에 맞춰지지 않는 것
        // 같아서 좀 밋밋해 보이는 게 있어서 그것들도 맞춰주면 좋을 것 같아"): what the game draws of the reception and of the pieces like it wears the hall's own
        // marble, gold, crystal and wax (Look3Moving.shader), which take the light that is in the hall where they are. By the start of the
        // game's material's name.
        static readonly (string start, string own)[] Own =
        {
            ("PR_PalaceStone", "MovingMarble"), (Course01v4Builder.ChainLook, "MovingGold"), ("Figure LDBA347_0.7_", "MovingGold"), ("Royal fan Gold", "MovingGold"),
            ("Hall regalia Wax", "MovingWax"), ("Hall regalia Flame", "MovingFlame"), ("Hall regalia Lustre", "MovingCrystal"),
            ("Pad FloatingPad_Top", "MovingPadTop"), ("Pad FloatingPad_Side", "MovingPadSide"), ("Pad JumpPad_Top", "MovingJumpTop"), ("Pad JumpPad_Side", "MovingJumpSide"),
            ("Falling chandelier silver", "MovingSilver"), ("Falling chandelier ruby", "MovingRuby"), ("Falling chandelier wax", "MovingWax"), ("Falling chandelier flame", "MovingFlame"),
            ("Fallen chandelier crystal", "MovingCrystal"), ("Hall ceiling web", "MovingMarble"),
        };

        static Material OwnFor(Material m)
        {
            foreach (var (start, own) in Own)
            {
                if (!m.name.StartsWith(start, System.StringComparison.Ordinal)) continue;
                var made = Resources.Load<Material>("PawnRushGrandStairHall/Look3/Hall3_" + own);
                if (made == null) { Debug.LogError("[대계단 홀] 움직이는 물건의 재질(Hall3_" + own + ")을 불러오지 못했습니다. 게임의 재질로 둡니다."); return null; }
                var copy = new Material(made) { name = m.name + " (hall picture)", renderQueue = m.renderQueue };
                // The mini game's court behind the exit is not this hall: its stone keeps the polish it had when the walls lost theirs.
                if (m.name.Contains(" (court)")) { copy.SetFloat("_Rough", .07f); copy.SetFloat("_RoughDrift", .05f); copy.SetFloat("_F0", .16f); }
                return copy;
            }
            return null;
        }

        // The approved gold (the hall's own, linear .93 .655 .285), its red carpet and its candle chandelier on what the game moves.
        static readonly Dictionary<Material, Material> retouched = new Dictionary<Material, Material>(), before = new Dictionary<Material, Material>();

        /// <summary>The game's material for a moving piece of this hall in the picture's colours (the same one when there is nothing to change).</summary>
        public static Material Retouched(Material m)
        {
            if (m == null || !showing || before.ContainsKey(m)) return m;
            if (retouched.TryGetValue(m, out var done) && done != null) return done;
            string n = m.name;
            var own = OwnFor(m);
            if (own != null)
            {
                retouched[m] = own;
                before[own] = m;
                return own;
            }
            var copy = n.StartsWith("Figure LDBA347", System.StringComparison.Ordinal) || n.StartsWith("Figure LF5EDDB", System.StringComparison.Ordinal) || n.StartsWith("Hub chandelier", System.StringComparison.Ordinal) || n.StartsWith("Rolling carpet", System.StringComparison.Ordinal) ? new Material(m) { name = n + " (hall picture)" } : null;
            if (copy == null) return m;
            if (n.StartsWith("Figure LDBA347", System.StringComparison.Ordinal)) Gild(copy);
            // the great chandelier in its own candles' light (the lamp that stood for it is in the baked picture now)
            if (n.StartsWith("Figure LDBA347_0.72_0.9", System.StringComparison.Ordinal)) Glow(copy, new Color(.50f, .20f, .04f));
            else if (n.StartsWith("Figure LF5EDDB", System.StringComparison.Ordinal)) Glow(copy, new Color(.42f, .25f, .10f));
            else if (n.StartsWith("Figure", System.StringComparison.Ordinal)) { }
            else if (n.EndsWith("crystal", System.StringComparison.Ordinal)) { copy.SetColor("_BaseColor", new Color(.80f, .84f, .88f)); copy.SetFloat("_Metallic", .55f); copy.SetColor("_EmissionColor", new Color(.16f, .165f, .17f)); }
            else if (n.EndsWith("bulb", System.StringComparison.Ordinal)) copy.SetColor("_EmissionColor", new Color(3.1f, 1.75f, .75f));
            else copy.SetColor("_BaseColor", new Color(1.2f, .30f, .50f));                    // the still carpet's red, over the game's own weave
            retouched[m] = copy;
            before[copy] = m;
            return copy;
        }

        static void Gild(Material m)
        {
            m.SetColor("_BaseColor", new Color(.968f, .829f, .571f));
            m.SetFloat("_Metallic", 1f);
            m.SetFloat("_Smoothness", .74f);
        }

        static void Glow(Material m, Color light)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", light);
        }

        static void Moving(Transform root, bool on)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (CourseVeil.IsOff(r)) continue;                // (one that the veil alone hides comes back in this very look)
                var slots = r.sharedMaterials;
                bool changed = false;
                for (int k = 0; k < slots.Length; k++)
                {
                    var m = slots[k];
                    if (m == null) continue;
                    var want = on ? Retouched(m) : before.TryGetValue(m, out var old) ? old : m;
                    if (want == m) continue;
                    slots[k] = want;
                    changed = true;
                }
                if (changed) r.sharedMaterials = slots;
            }
        }

        /// <summary>Keeps to the look switch, and hides what is added to the old hall after it was dressed.</summary>
        sealed class Follow : MonoBehaviour
        {
            public GrandStairHall hall;
            bool shown = true, late, near = true, shaded = true;
            int looks;
            GameObject shade;
            readonly List<Light> out_ = new List<Light>();

            public void Lamps(bool off)
            {
                if (off) { foreach (var l in GetComponentsInChildren<Light>(true)) if (l.enabled && System.Array.IndexOf(GrandStairHallPicture.Lamps, l.name) >= 0) { l.enabled = false; out_.Add(l); } }
                else { foreach (var l in out_) if (l != null) l.enabled = true; out_.Clear(); }
            }

            void OnTransformChildrenChanged() { late = true; looks = 0; }

            void Look()
            {
                var eye = ZoneLight.View();
                if (eye == null) return;
                float z = hall.transform.InverseTransformPoint(eye.transform.position).z, spare = near ? 1.5f : 0f;
                near = z > Within.x - spare && z < Within.y + spare;
                shaded = z > ShadeFrom - (shaded ? .5f : 0f);
            }

            void LateUpdate()
            {
                Look();
                if (shade == null) { var t = hall.transform.Find(ViewName + "/Shade"); if (t != null) shade = t.gameObject; }
                if (shade != null && shade.activeSelf != shaded) shade.SetActive(shaded);
                bool want = Wanted && near;
                if (want == shown && !late) return;
                shown = want;
                Show(hall, want);
                late = late && ++looks < 5;                     // a branch fills itself in the frames after it is hung
            }
        }

        /// <summary>Shows the new picture or the old one.</summary>
        public static void Show(GrandStairHall hall, bool on)
        {
            var view = hall.transform.Find(ViewName);
            showing = on && view != null;
            if (view != null) view.gameObject.SetActive(on);
            foreach (var r in Replaced(hall.transform)) CourseVeil.SetOff(r, on && view != null);
            Receive(hall.transform, view, on && view != null);
            if (hall.TryGetComponent(out Follow follow)) follow.Lamps(on && view != null);
            Moving(hall.transform, on && view != null);
        }

        // The reception as the game lays it, and as the picture holds it.
        static void Receive(Transform root, Transform view, bool on)
        {
            var still = view != null ? view.Find(ReceptionName) : null;
            bool with = on && Reception && still != null;
            if (still != null) still.gameObject.SetActive(with);
            if (view != null) foreach (Transform piece in view) if (piece.name.StartsWith(PlainName, System.StringComparison.Ordinal)) piece.gameObject.SetActive(!with);
            foreach (string at in new[] { Course01v4Builder.RegaliaName, GrandStairHallBuilder.DetourName })
            {
                var laid = root.Find(GrandStairHall.ContentName + "/" + at);
                if (laid == null) continue;
                foreach (var r in laid.GetComponentsInChildren<Renderer>(true))
                {
                    bool older = StairHallRegalia.OlderHallOnly(r.name), held = StairHallRegalia.InPicture(r.name);
                    if (!older && !held && at != Course01v4Builder.RegaliaName) continue;     // the fallen chandelier in the flower bed: the game's in any case
                    CourseVeil.SetOff(r, on && (older || held || !with));
                    if (still != null && StairHallRegalia.ShadesPicture(r.name)) Shade(still, r);
                }
            }
            foreach (var part in root.GetComponentsInChildren<Transform>(true))              // the floating stones' columns, the glass stones' empty frames
                if (part.name == Course01v4Builder.StoneColumnName || part.name == GuessBridge.EmptyFrame) foreach (var r in part.GetComponentsInChildren<Renderer>(true)) CourseVeil.SetOff(r, on && !with);
        }

        // Nothing in the picture throws a shadow, and the reception's fall on the hall's floors and on whoever runs there: copies of the game's
        // own pieces that throw theirs and are not seen. Copies, not those pieces themselves set to throw only a shadow: every PC plans the
        // eagle's ways from them (CourseEagleWalls passes over what only throws a shadow), and they have to look the same to it on every PC,
        // wherever each one's camera is.
        static void Shade(Transform still, Renderer piece)
        {
            string name = "Shadow of " + piece.name;
            if (still.Find(name) != null || !piece.TryGetComponent(out MeshFilter shape)) return;     // (the balustrade is there fine and plain: one is enough)
            var copy = new GameObject(name) { layer = piece.gameObject.layer };
            copy.transform.SetParent(piece.transform, false);
            copy.transform.SetParent(still, true);
            copy.AddComponent<MeshFilter>().sharedMesh = shape.sharedMesh;
            var thrown = copy.AddComponent<MeshRenderer>();
            thrown.sharedMaterials = piece.sharedMaterials;
            thrown.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            thrown.receiveShadows = false;
            thrown.lightProbeUsage = LightProbeUsage.Off;
            thrown.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        static IEnumerable<Renderer> Replaced(Transform root)
        {
            foreach (string at in Branches)
            {
                var branch = root.Find(at);
                if (branch == null) continue;
                foreach (var r in branch.GetComponentsInChildren<Renderer>(true)) if (!Under(r.transform, branch, Drawn)) yield return r;
            }
            var content = root.Find(GrandStairHall.ContentName);
            if (content == null) yield break;
            foreach (var r in content.GetComponentsInChildren<Renderer>(true))
                foreach (string piece in Pieces) if (r.name.StartsWith(piece, System.StringComparison.Ordinal)) { yield return r; break; }
        }

        static bool Under(Transform t, Transform top, string[] names)
        {
            for (; t != null && t != top; t = t.parent) foreach (string n in names) if (t.name == n) return true;
            return false;
        }
    }
}
