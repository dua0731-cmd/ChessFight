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
    // R1126 (12-21): moved to the round registry hall (option A, KingsCabinetHall): the place's box is the hall, the lamps hang
    // over its way (shelves, abacus, number board, each ladder step, the gallery, round the tower, its top, the King's room)
    // and the wash lights the number board instead of the ink wall.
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
        // The building in the cabinet's frame (R1126, 12-21: the round registry hall, KingsCabinetHall): the hall and its
        // vestibule, floor to ceiling.
        static readonly Bounds Area = new Bounds(new Vector3(KingsCabinetHall.CX, KingsCabinetHall.Top * .5f, KingsCabinetHall.CZ - 1.5f),
                                                 new Vector3(2f * (KingsCabinetHall.R + 1f), KingsCabinetHall.Top + 2f, 2f * (KingsCabinetHall.R + 1f) + 3f));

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
            zone.Roof = 1f;   // R1221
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

        // One chandelier: where its light hangs (the cabinet's frame), the floor under it and what its chain hangs from.
        struct Lamp
        {
            public Vector3 at;
            public float floor, ceiling;
            public Lamp(float x, float floor, float z, float over = 8.5f, float ceiling = KingsCabinetHall.Top)
            {
                at = new Vector3(x, floor + over, z);
                this.floor = floor;
                this.ceiling = ceiling;
            }
            public Lamp(Vector2 p, float floor, float over = 8.5f, float ceiling = KingsCabinetHall.Top) : this(p.x, floor, p.y, over, ceiling) { }
        }

        public const float LampIntensity = 30f, LampRange = 20f, LampAngle = 150f, LampInner = 100f;
        public static readonly Color LampColor = new Color(1f, .95f, .88f);

        // R1126 (12-21): over the round registry hall's way - the shelves, the belt's landing and the abacus, the board's top,
        // the ladder stages, the east gallery, round the tower (outside its columns: the waist and the top are lit from
        // the sides), the top and the King's room.
        static List<Lamp> Lamps()
        {
            const float Ceiling = KingsCabinetHall.Top;
            var list = new List<Lamp>
            {
                new Lamp(-6f, 0f, 9f), new Lamp(6f, 0f, 9f), new Lamp(-6f, 0f, 18f), new Lamp(6f, 0f, 18f),
                new Lamp(0f, KingsCabinetHall.BeltTop, 41.5f, 7.5f), new Lamp(0f, KingsCabinetHall.BeltTop, 47.5f, 7.5f),
                // under the King's room (its floor is 21.4 m up): short chains
                new Lamp(5.5f, KingsCabinetHall.BoardTop, 53.8f, 6.5f, KingsCabinetHall.KingY - KingsCabinetHall.KingT),
            };
            for (int k = 0; k < 3; k++)
                list.Add(new Lamp(KingsCabinetHall.At(23.4f, (KingsCabinetHall.StageCw[k] + KingsCabinetHall.StageCw[k + 1]) * .5f), KingsCabinetHall.StageY(k), 7.5f));
            list.Add(new Lamp(KingsCabinetHall.At(23.5f, 84f), KingsCabinetHall.GalleryY, 7f));
            foreach (float cw in new[] { 90f, 210f, 330f })
                list.Add(new Lamp(KingsCabinetHall.At(11f, cw), KingsCabinetHall.WaistY, 8f));
            foreach (float cw in new[] { 50f, 350f })
                list.Add(new Lamp(KingsCabinetHall.At(5.4f, cw), KingsCabinetHall.TopY, 5.5f, Ceiling));
            list.Add(new Lamp(-3.5f, KingsCabinetHall.KingY, 52.5f, 5.5f));
            list.Add(new Lamp(3.5f, KingsCabinetHall.KingY, 52.5f, 5.5f));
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
                float ceiling = lamp.ceiling;
                YardKit.Cylinder(c, "KC chandelier chain", new Vector3(0f, (ceiling - lamp.at.y) * .5f, 0f), Vector3.up, .05f, ceiling - lamp.at.y,
                                 YardKit.Iron, YardKit.Solid.None);
            }
            // The number board's face, washed from over the abacus (its flaps are the way up: they must read).
            Spot(group, "KC number board wash", new Vector3(0f, 10f, 42f), new Vector3(0f, -5.6f, KingsCabinetHall.BoardZ - 42f), 60f, 18f, 80f, 60f);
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
