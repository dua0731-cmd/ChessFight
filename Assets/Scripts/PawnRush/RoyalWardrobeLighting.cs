using ChessFight.Game;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's own light (R1154), the way of the King's cabinet's (KingsCabinetLighting): the wardrobe is a closed
    // room - its roof keeps the sun out - so a course's look over it would leave only dim ambient light. In code, in Play:
    //   lamps   under every chandelier of the hall's ceiling (the grey box's "RW hall chandelier") a wide spot straight down
    //           for the ways and the floor, and a soft one up for the cream vault round it. No shadows: many lamps, and the
    //           pieces' own contact shadows are the game's.
    //   closets a small warm light behind every closet's signal, on the garments and the ladder.
    //   board   one low light from beyond the gate, along the ironing board: under the chandeliers alone, straight from above, the
    //           robe's folds do not show, and they and their going flat are the map's maker's wish.
    //   place   ZoneLight "Royal wardrobe": the sun out inside, the sky's light let in as light that has bounced off cream
    //           walls (hardly warm: the user wants nothing yellowish), faded by the camera's distance from the room's box.
    // Pictures and light only: nothing a pawn meets changes. The signals' lamps keep their own glow (VaultCue).
    public sealed class RoyalWardrobeLighting : MonoBehaviour
    {
        public const string SectionKey = "3-4_RoyalWardrobe";
        /// <summary>Off: no lamps and no place's light (the grey box as it was).</summary>
        public static bool Enabled = true;

        [Header("The place (ZoneLight)")]
        public float ambientScale = .9f;
        [Range(0f, 1f)] public float ambientNeutral = .5f;
        public Color ambientTint = new Color(1f, .96f, .91f);
        [Range(0f, 1f)] public float sunScale = 0f;
        [Range(0f, 1f)] public float flatSunScale = 1f;   // with the upgrade off the pieces' flat look is lit by the sun alone

        // The chandeliers hang 18 m over the lanes and 13 over the ironing board, 9.3 m apart: about three of them light a
        // spot, together 0.5 on the lanes' floor (E = I cos^3 / h^2).
        const float DownIntensity = 55f, DownRange = 42f, DownAngle = 150f, DownInner = 95f;
        const float UpIntensity = 9f, UpRange = 13f, UpAngle = 165f, UpInner = 90f;
        // Under the ceiling's hook: the middle of the candles.
        const float CandlesUnderHook = 3.4f;
        static readonly Color LampColor = new Color(1f, .95f, .89f);

        const float ClosetIntensity = 1.1f, ClosetRange = 3.6f;
        static readonly Color ClosetColor = new Color(1f, .84f, .64f);

        // Far away, so that what hangs on the last rail is hardly brighter than the board behind it.
        static readonly Vector3 BoardFrom = new Vector3(-14f, 34f, 236f), BoardTo = new Vector3(0f, 12f, 148f);
        const float BoardIntensity = 4200f, BoardRange = 150f, BoardAngle = 34f, BoardInner = 22f;

        const float BlendMetres = 10f;
        // The room in the section's frame: the chamber's width, from the doorway to the gate, floor to roof.
        static readonly Bounds Area = new Bounds(new Vector3(0f, 14.5f, 93.5f), new Vector3(49f, 33f, 188f));

        ZoneLight zone;

        // ------------------------------------------------------------------ the wardrobe's own map (no course look over it)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterMap()
        {
            foreach (var m in GfxMapLights.Maps) if (m.Key == SectionKey) return;
            GfxMapLights.Maps.Add(new GfxMapLights.Map
            {
                Key = SectionKey,
                Concept = "the palace's robing room: chandeliers under a cream vault, ink blue and walnut below (RoyalWardrobeLighting)",
                // OwnLook: GameCourses adds only this look's shafts (none: the sun is out inside) and no grade
                Look = new GameCourses.Look { Name = "Royal wardrobe", ShaftIntensity = 0f },
                // no lid (the room has its own roof), no lamps of the rig's: the chandeliers are hung here
                Rig = new GfxMapLights.Rig
                {
                    Lid = false, ClearGlass = false, FixtureBoost = 1f, FixtureReach = 1f, LampIntensity = 0f, UplightIntensity = 0f,
                    GoalIntensity = 0f, StageIntensity = 0f, HeartIntensity = 0f, FloorGloss = 0f,
                },
                OwnLook = true,
                OwnGrade = false,
            });
        }

        /// <summary>Lights the room; `content` holds the built grey box.</summary>
        public static void Build(GameObject content)
        {
            if (Enabled && content.GetComponent<RoyalWardrobeLighting>() == null) content.AddComponent<RoyalWardrobeLighting>();
        }

        void Awake()
        {
            var group = new GameObject("RW light (chandeliers)").transform;
            group.SetParent(transform, false);
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "RW hall chandelier")
                {
                    Vector3 candles = t.position + Vector3.down * CandlesUnderHook;
                    Spot(group, "RW chandelier light", candles, Vector3.down, DownIntensity, DownRange, DownAngle, DownInner, LampColor);
                    Spot(group, "RW chandelier light up", candles, Vector3.up, UpIntensity, UpRange, UpAngle, UpInner, LampColor);
                }
                else if (t.name.StartsWith("Cue wardrobe ", System.StringComparison.Ordinal))
                {
                    var lamp = Hang(group, "RW closet light", t.position + transform.rotation * new Vector3(0f, -.2f, .55f), LightType.Point);
                    lamp.intensity = ClosetIntensity;
                    lamp.range = ClosetRange;
                    lamp.color = ClosetColor;
                }
            }
            Vector3 from = transform.TransformPoint(BoardFrom), to = transform.TransformPoint(BoardTo);
            Spot(group, "RW board light", from, to - from, BoardIntensity, BoardRange, BoardAngle, BoardInner, LampColor);
        }

        static void Spot(Transform parent, string name, Vector3 at, Vector3 aim, float intensity, float range, float angle, float inner, Color color)
        {
            var light = Hang(parent, name, at, LightType.Spot);
            light.transform.rotation = Quaternion.LookRotation(aim, Mathf.Abs(aim.normalized.y) > .9f ? Vector3.forward : Vector3.up);
            light.spotAngle = angle;
            light.innerSpotAngle = inner;
            light.intensity = intensity;
            light.range = range;
            light.color = color;
        }

        static Light Hang(Transform parent, string name, Vector3 at, LightType kind)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var light = go.AddComponent<Light>();
            light.type = kind;
            light.shadows = LightShadows.None;
            ZoneLight.Own(light);
            return light;
        }

        void Start()
        {
            zone = ZoneLight.Add("Royal wardrobe");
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
            zone.Ease(ZoneLight.Inside(transform, Area, BlendMetres));
        }

        void OnDisable()
        {
            if (zone != null) zone.Weight = 0f;
        }

        void OnDestroy() => zone?.Remove();
    }
}
