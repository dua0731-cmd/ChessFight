using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;

namespace ChessFight.PawnRush
{
    // The King's cabinet's own light (R1126 follow-up, 2026-12-20; the user in Unity: "왕의 집무실 맵 자체가 조명 세팅이 잘못돼있는지
    // 엄청 어두워서 보이는게 거의 없어. 확인하고 수정해줘").
    // Why it was dark: the cabinet is a closed building - the roof's ceiling slab at 26 m over every room (Roof.cs, since
    // 12-16) keeps the sun out - and it had no light of its own, so it took course 3's plain darker interior
    // (GfxMapLights.Course3Default: .45 of the sky's light, a shadow lid) on slate walls. Inside only that dim ambient was left.
    // Now, like the kitchen (RoyalKitchenLighting), a map of its own (no course look over it) and two parts in code:
    //   lamps   chandeliers over the way, each a wide spot straight down with no shadows (sized as GfxMapPlans' halls: about
    //           0.5 of light on the floor under it, I = E d^2 / (cos W)), and a wash on the ink wall's face. Built with the
    //           grey box (Build), so they light it with the graphics upgrade on or off. The chandeliers are pictures.
    //   place   ZoneLight "King's cabinet": the sky's light let in brighter and a little warm (bounced off the rooms), the
    //           sun put out inside (the ceiling keeps it out; past the shadow distance the floors would stand in full sun)
    //           - kept for the flat look with the upgrade off, as the kitchen does. Faded by the camera's distance from
    //           the building's box over BlendMetres, so the open yard keeps its sun.
    // Pictures and light only: nothing a pawn meets changes.
    public sealed class KingsCabinetLighting : MonoBehaviour
    {
        public const string SectionKey = "3-5_KingsCabinet";
        /// <summary>Off: Build adds nothing (CabinetLightLeakCheck's baseline, the cabinet as it was before its light).</summary>
        public static bool Enabled = true;

        [Header("The place (ZoneLight)")]
        // R1126 (12-20, measured in Unity by CabinetLightLeakCheck: 1.5 and lamps at 46 gave a white pawn 142 .. 162 of 255 and
        // grey floors near white, 180 .. 195; the grand stair hall's is 114, the kitchen's 129 .. 140): 1.0 and 30
        public float ambientScale = 1f;
        [Range(0f, 1f)] public float ambientNeutral = .5f;
        public Color ambientTint = new Color(1f, .94f, .86f);
        [Range(0f, 1f)] public float sunScale = 0f;
        [Range(0f, 1f)] public float flatSunScale = 1f;   // with the upgrade off the pieces' flat look is lit by the sun alone

        const float BlendMetres = 10f;
        // The building in the cabinet's frame: inside the counter wall to the north wall, up into the crown tower.
        static readonly Bounds Area = new Bounds(new Vector3(0f, 22f, 71.2f), new Vector3(81f, 50f, 81.6f));

        Transform frame;
        ZoneLight zone;

        // ------------------------------------------------------------------ the cabinet's own map (no course look over it)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterMap()
        {
            foreach (var m in GfxMapLights.Maps) if (m.Key == SectionKey) return;
            GfxMapLights.Maps.Add(new GfxMapLights.Map
            {
                Key = SectionKey,
                Concept = "the King's office on the day of petitions: chandeliers over the way, the sky's light let in warm (KingsCabinetLighting)",
                // OwnLook: GameCourses adds only this look's shafts (none: the sun is out inside) and no grade
                Look = new GameCourses.Look { Name = "King's cabinet", ShaftIntensity = 0f },
                // no lid (the building has its own roof), no lamps of the rig's: the chandeliers are the builder's
                Rig = new GfxMapLights.Rig
                {
                    Lid = false, ClearGlass = false, FixtureBoost = 1f, FixtureReach = 1f, LampIntensity = 0f, UplightIntensity = 0f,
                    GoalIntensity = 0f, StageIntensity = 0f, HeartIntensity = 0f, FloorGloss = 0f,
                },
                OwnLook = true,
                OwnGrade = false,
            });
        }

        public void Configure(Transform cabinetFrame) => frame = cabinetFrame;

        void Start()
        {
            if (frame == null) frame = transform;
            zone = ZoneLight.Add("King's cabinet");
            Look();
        }

        void Look()
        {
            zone.KeepSun = true;
            zone.TurnSun = false;
            zone.SunScale = GameGfx.Upgrade ? sunScale : flatSunScale;
            zone.SoftShadows = false;
            zone.AmbientScale = ambientScale;
            zone.AmbientNeutral = ambientNeutral;
            zone.AmbientTint = ambientTint;
            zone.Fog = false;
        }

        void LateUpdate()
        {
            if (zone == null) return;
            Look();
            zone.Ease(ZoneLight.Inside(frame, Area, BlendMetres));
        }

        void OnDisable()
        {
            if (zone != null) zone.Weight = 0f;
        }

        void OnDestroy() => zone?.Remove();

        // ------------------------------------------------------------------ the chandeliers (built with the grey box)

        // One chandelier: where its light hangs (the cabinet's frame) and the floor under it.
        struct Lamp
        {
            public Vector3 at;
            public float floor;
            public Lamp(float x, float floor, float z, float over = 8.5f) { at = new Vector3(x, floor + over, z); this.floor = floor; }
        }

        public const float LampIntensity = 30f, LampRange = 20f, LampAngle = 150f, LampInner = 100f;
        public static readonly Color LampColor = new Color(1f, .95f, .88f);

        static List<Lamp> Lamps()
        {
            var list = new List<Lamp>
            {
                // the reception (0)
                new Lamp(-18f, 0f, 36.5f), new Lamp(-6f, 0f, 36.5f), new Lamp(6f, 0f, 36.5f),
                // the fan's step 1 box
                new Lamp(17.2f, KingsCabinetBuilder.Step1, 38f),
            };
            // round the fan (step 1 then step 2), over the way's middle
            foreach (float a in new[] { 300f, 335f })
            {
                var p = KingsCabinetBuilder.Polar(KingsCabinetBuilder.FanX, KingsCabinetBuilder.FanZ, KingsCabinetBuilder.FanR, a);
                list.Add(new Lamp(p.x, KingsCabinetBuilder.Step1, p.y));
            }
            foreach (float a in new[] { 15f, 48f, 80f })
            {
                var p = KingsCabinetBuilder.Polar(KingsCabinetBuilder.FanX, KingsCabinetBuilder.FanZ, KingsCabinetBuilder.FanR, a);
                list.Add(new Lamp(p.x, KingsCabinetBuilder.Step2, p.y));
            }
            // the registry and scriptorium floor (4.4)
            float zs = (KingsCabinetBuilder.ScribeZ0 + KingsCabinetBuilder.ScribeZ1) * .5f;
            foreach (float x in new[] { 13f, 3f, -7f, -16f }) list.Add(new Lamp(x, KingsCabinetBuilder.LoftY, zs));
            // the half-moon gallery (8.8)
            foreach (float a in new[] { 245f, 212f, 180f, 148f, 115f })
            {
                var p = KingsCabinetBuilder.Polar(KingsCabinetBuilder.MoonX, KingsCabinetBuilder.MoonZ, KingsCabinetBuilder.MoonR, a);
                list.Add(new Lamp(p.x, KingsCabinetBuilder.UpperY, p.y));
            }
            // the ministers' gallery
            float zn = (KingsCabinetBuilder.NorthLegZ0 + KingsCabinetBuilder.NorthLegZ1) * .5f;
            list.Add(new Lamp(-12f, KingsCabinetBuilder.UpperY, zn));
            list.Add(new Lamp(-3f, KingsCabinetBuilder.UpperY, zn));
            // the partition's top and the ledge (13.2), the sill (17.6), the King's room (22): under the crown tower
            list.Add(new Lamp(6f, KingsCabinetBuilder.BenchY, 97f));
            list.Add(new Lamp(25f, KingsCabinetBuilder.SillY, 95.5f));
            list.Add(new Lamp(12f, KingsCabinetBuilder.KingY, 108f, 7f));
            list.Add(new Lamp(26f, KingsCabinetBuilder.KingY, 108f, 7f));
            return list;
        }

        // The lamps, their pictures and the place's light, under `parent` (the cabinet's frame).
        public static void Build(Transform parent, Transform cabinetRoot)
        {
            if (!Enabled) return;
            var group = new GameObject("KC light (chandeliers)").transform;
            group.SetParent(parent, false);
            var brass = YardKit.Gold;
            var glow = YardKit.Lamp;
            foreach (var lamp in Lamps())
            {
                Spot(group, "KC chandelier light", lamp.at + Vector3.down * .6f, Vector3.down, LampIntensity, LampRange, LampAngle, LampInner);
                // the chandelier: a brass ring of candles round a glowing bowl, on a chain to the ceiling where there is one
                var c = new GameObject("KC chandelier").transform;
                c.SetParent(group, false);
                c.localPosition = lamp.at;
                YardKit.Ring(c, "KC chandelier ring", Vector3.zero, Vector3.up, .9f, .08f, .08f, 16, brass, YardKit.Solid.None);
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4f;
                    YardKit.Ball(c, "KC chandelier candle", new Vector3(Mathf.Cos(a) * .9f, .18f, Mathf.Sin(a) * .9f), .16f, glow, YardKit.Solid.None);
                }
                YardKit.Ball(c, "KC chandelier bowl", new Vector3(0f, -.2f, 0f), .55f, glow, YardKit.Solid.None);
                // (the well and the King's room are open up into the crown tower: no ceiling at 26 m there)
                bool tower = lamp.at.x > KingsCabinetBuilder.TowerX0 && lamp.at.x < KingsCabinetBuilder.TowerX1 && lamp.at.z > KingsCabinetBuilder.TowerZ0;
                float ceiling = tower ? KingsCabinetBuilder.TowerTop : KingsCabinetBuilder.Ceiling;
                YardKit.Cylinder(c, "KC chandelier chain", new Vector3(0f, (ceiling - lamp.at.y) * .5f, 0f), Vector3.up, .05f, ceiling - lamp.at.y,
                                 YardKit.Iron, YardKit.Solid.None);
            }
            // The ink wall's face, washed from the scriptorium floor (the wall is the map's only climb: it must read).
            float zs = (KingsCabinetBuilder.ScribeZ0 + KingsCabinetBuilder.ScribeZ1) * .5f;
            Spot(group, "KC ink wall wash", new Vector3(KingsCabinetBuilder.InkWallX + 9f, KingsCabinetBuilder.LoftY + 6.5f, zs),
                 new Vector3(-9f, -3.4f, 0f), 60f, 18f, 80f, 60f);
            if (cabinetRoot != null && cabinetRoot.GetComponent<KingsCabinetLighting>() == null)
                cabinetRoot.gameObject.AddComponent<KingsCabinetLighting>().Configure(parent);
            else if (cabinetRoot != null)
                cabinetRoot.GetComponent<KingsCabinetLighting>().Configure(parent);
        }

        static Light Spot(Transform parent, string name, Vector3 at, Vector3 aim, float intensity, float range, float angle, float inner)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.LookRotation(aim.normalized, Mathf.Abs(aim.normalized.y) > .9f ? Vector3.forward : Vector3.up);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.spotAngle = angle;
            light.innerSpotAngle = inner;
            light.intensity = intensity;
            light.range = range;
            light.color = LampColor;
            light.shadows = LightShadows.None;
            ZoneLight.Own(light);
            return light;
        }
    }
}
