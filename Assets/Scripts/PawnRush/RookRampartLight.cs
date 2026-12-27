using ChessFight.Game;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The rook rampart's own share of the light (R1153): the round's sun, sky, fog and grade stay as they are (JY: "1코스,
    // 2코스, 3코스 다 시간은 그냥 아침이야. 맵을 진행할수록 해 위치가 변하는 기믹은 없어"), but the way goes north and the walls it climbs face
    // south, away from that sun, so they stood in one flat shade. A second light without shadows from where the runner comes
    // brings their stones out, as the carriage yard's fill does (YardAtmosphere). It fades in and out with the camera like
    // every place's light (ZoneLight, R734). Pictures only.
    // JY saw it on 2026-12-24 and called the screen close to the final graphics they have in mind ("거의 내가 생각했던 최종 그래픽에
    // 가까워서"): this light is most of the reason (Docs/Environment/GRAPHICS_LOOK.md). Change it only when they ask.
    public sealed class RookRampartLight : MonoBehaviour
    {
        public static bool Enabled = true;

        [Tooltip("The fill's colour (linear) at full weight")]
        public Color fill = new Color(.80f, .66f, .50f);
        [Tooltip("Where it comes from, in the section's frame (x east, y up, z north)")]
        public Vector3 from = new Vector3(-.55f, .42f, -.72f);
        [Range(0f, 2f)] public float strength = 1f;

        const float BlendMetres = 24f;   // P62: every place fades over 24 m from its box
        // The section in its frame, the glacis to its exit. Wide and high past the castle, so that its stones keep their colour for a
        // free camera that looks at it from beside or above; along the course (z) only the section and the court at its end
        // (SectionCourtLight.Inside, R1178), the next places have their own light.
        static readonly Bounds Area = new Bounds(new Vector3(0f, 49f, 67.5f), new Vector3(320f, 110f, 171f));

        ZoneLight zone;
        Light lamp;

        public float Weight { get; private set; }

        public static void AddTo(GameObject content)
        {
            if (Enabled && content.GetComponent<RookRampartLight>() == null) content.AddComponent<RookRampartLight>();
        }

        void Start()
        {
            lamp = new GameObject("Rook rampart fill").AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.type = LightType.Directional;
            lamp.shadows = LightShadows.None;
            lamp.enabled = false;
            ZoneLight.Own(lamp);   // never taken for the round's sun
            zone = ZoneLight.Add("Rook rampart");
            zone.KeepSun = true;
            // The sky's own light, which comes out at about .6 of it: ZoneLightMixer makes up for the ambient intensity in the
            // scene's share alone. The look JY likes has that in it, less blue in the shade, so neither is to be "put right".
            zone.AmbientScale = 1f;
        }

        void LateUpdate()
        {
            if (zone == null) return;
            Weight = zone.Ease(SectionCourtLight.Inside(transform, Area, BlendMetres));
            float now = Weight * strength;
            bool on = now > .002f;
            if (lamp.enabled != on) lamp.enabled = on;
            if (!on) return;
            lamp.color = fill.gamma;
            lamp.intensity = now;
            lamp.transform.localRotation = Quaternion.LookRotation(-from.normalized);
        }

        void OnDisable()
        {
            if (zone != null) zone.Weight = 0f;
            if (lamp != null) lamp.enabled = false;
        }

        void OnDestroy() => zone?.Remove();
    }
}
