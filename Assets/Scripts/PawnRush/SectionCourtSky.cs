using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // R1178: a wall with the game's sky on it, standing behind a court (SectionCourtKit.Layout.skies). The sections a round
    // goes on to are built to be seen from inside: over the palace's front, and out of the reception hall's windows, their
    // plain outsides stood in the air. The wall hides them and cannot be told from the sky round it: its shader
    // (GfxSkyWall, GfxSky's own mapping) shows at each point the sky in the direction it is seen in, with the numbers of the
    // sky the scene has at this moment (the carriage yard's midday is a brighter one). Drawn from the court's side only, so
    // from the sections behind it there is nothing there. In the Royal Observatory it shows that hall's night (R1217); under
    // a sky that is neither (the tools' plain ones) it is not drawn at all. A picture: nothing collides with it, and the eagle's and the camera's searches pass over a "sky".
    [DefaultExecutionOrder(10001)]   // after the light mixer and whatever else sets the sky in this frame
    [DisallowMultipleComponent]
    public sealed class SectionCourtSky : MonoBehaviour
    {
        static readonly int Panorama = Shader.PropertyToID("_Panorama"), Exposure = Shader.PropertyToID("_Exposure"),
            Turn = Shader.PropertyToID("_Turn"), Tint = Shader.PropertyToID("_Tint");

        static Material paint;                              // one for every wall there is: they all show the one sky
        static Material night;                              // R1217: the same under the Royal Observatory's night
        static Material nightOf;
        static Mesh square;

        MeshRenderer wall;

        // min and max: its lower left and upper right corners, in the court's frame. It looks toward -z, at the court.
        public static SectionCourtSky Make(Transform court, Vector3 min, Vector3 max)
        {
            if (paint == null)
            {
                var kept = Resources.Load<Material>(SectionCourtKit.Folder + "Materials/PRC_SkyWall");
                if (kept == null || !kept.shader.isSupported) return null;
                paint = new Material(kept) { name = "PRC_SkyWall (the scene's)" };
            }
            if (square == null)
            {
                square = new Mesh
                {
                    name = "Court sky",
                    vertices = new[] { new Vector3(0f, 0f), new Vector3(0f, 1f), new Vector3(1f, 1f), new Vector3(1f, 0f) },
                    normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
                    triangles = new[] { 0, 1, 2, 0, 2, 3 },
                };
                square.RecalculateBounds();
            }
            var t = SectionCourtKit.Group(court, "Court sky", min);
            t.localScale = new Vector3(max.x - min.x, max.y - min.y, 1f);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = square;
            var sky = t.gameObject.AddComponent<SectionCourtSky>();
            sky.wall = t.gameObject.AddComponent<MeshRenderer>();
            sky.wall.sharedMaterial = paint;
            sky.wall.shadowCastingMode = ShadowCastingMode.Off;
            sky.wall.receiveShadows = false;
            sky.wall.lightProbeUsage = LightProbeUsage.Off;
            sky.wall.reflectionProbeUsage = ReflectionProbeUsage.Off;
            sky.wall.enabled = false;
            sky.LateUpdate();
            return sky;
        }

        void LateUpdate()
        {
            if (wall == null) return;
            var sky = RenderSettings.skybox;
            bool game = sky != null && sky.HasProperty(Panorama), dark = !game && Night(sky);
            if (wall.enabled != (game || dark)) wall.enabled = game || dark;
            if (dark && wall.sharedMaterial != night) wall.sharedMaterial = night;
            if (!game || paint == null) return;
            if (wall.sharedMaterial != paint) wall.sharedMaterial = paint;
            paint.SetTexture(Panorama, sky.GetTexture(Panorama));
            paint.SetFloat(Exposure, sky.GetFloat(Exposure));
            paint.SetFloat(Turn, sky.GetFloat(Turn));
            paint.SetColor(Tint, sky.GetColor(Tint));
        }

        // Is this the observatory's night (its paint made ready)?
        static bool Night(Material sky)
        {
            if (sky == null || sky.shader == null || sky.shader.name != "ChessFight/RoyalObservatory/NightSkybox") return false;
            if (night == null)
            {
                var shader = Resources.Load<Shader>("RoyalObservatory/Materials/RO_NightSkyWall");
                if (shader == null || !shader.isSupported) return false;
                night = new Material(shader) { name = "RO_NightSkyWall (the scene's)" };
                nightOf = null;
            }
            if (nightOf != sky)
            {
                int queue = night.renderQueue;
                night.CopyPropertiesFromMaterial(sky);
                night.renderQueue = queue;
                nightOf = sky;
            }
            return true;
        }
    }
}
