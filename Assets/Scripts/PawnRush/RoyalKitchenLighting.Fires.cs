using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
using B = ChessFight.PawnRush.RoyalKitchenBuilder;
using T = ChessFight.PawnRush.RoyalKitchenTimes;

namespace ChessFight.PawnRush
{
    // R1097 kitchen light (12-17): the kitchen shader's lights (KitchenLit.shader's globals), set every frame.
    //   fire     three lines (the hearth's 40 m bed, the ash pit's 36 m trench, the range's row of burners) and the three
    //            pans' fires, where RoyalKitchenFx draws them (its FireBoxes), as strong as its lights are this frame
    //   windows  the six rows of high windows the walls were modelled with (rk_walls.py: sill 16.2 m, opening 2.6 m wide,
    //            straight to 19.2 m and a round head to 20.5 m), and a soft glow behind each window's grate so it reads
    //            as the light's source
    public sealed partial class RoyalKitchenLighting
    {
        static readonly int LineAId = Shader.PropertyToID("_RKLineA"), LineBId = Shader.PropertyToID("_RKLineB"),
                            LineColorId = Shader.PropertyToID("_RKLineColor"), PointId = Shader.PropertyToID("_RKPoint"),
                            PointColorId = Shader.PropertyToID("_RKPointColor"), WinAId = Shader.PropertyToID("_RKWinA"),
                            WinBId = Shader.PropertyToID("_RKWinB"), WinNId = Shader.PropertyToID("_RKWinN"),
                            WinColorId = Shader.PropertyToID("_RKWinColor"), SkyId = Shader.PropertyToID("_RKSky"),
                            GroundId = Shader.PropertyToID("_RKGround"), SmokeId = Shader.PropertyToID("_RKSmoke"),
                            SmokeLayerId = Shader.PropertyToID("_RKSmokeLayer");

        // the shader's array lengths (RK_LINES, RK_POINTS, RK_WINDOWS): always set whole
        readonly Vector4[] lineA = new Vector4[3], lineB = new Vector4[3], lineColor = new Vector4[3];
        readonly Vector4[] point = new Vector4[3], pointColor = new Vector4[3];
        readonly Vector4[] winA = new Vector4[6], winB = new Vector4[6], winN = new Vector4[6];

        // ------------------------------------------------------------------ where the fire is (kitchen frame)

        // the hearth's bed (RoyalKitchenFx Fires: its FireBox spans WestX0 .. LandingX0 less .3 m each end, under the mantle
        // MantleZ0 .. MantleZ1, from y 1); the light along its flames' middle
        const float HearthY = 2f, HearthReach = 75f, HearthRadius = 2f;
        // the ash pit's beds (every 6 m from HobZ0 + 3), sunk to PitY: its light at the trench's mouth, so the floor round
        // it is grazed and the pit's walls glow
        const float PitY = -.8f, PitReach = 45f, PitRadius = 2.5f;
        // the range's burners (x 45, every 8 m from HobZ0 + 4 to WoodZ0, flames 2.6 m tall on HobY)
        const float BurnerX = 45f, BurnerReach = 30f, BurnerRadius = 1.7f;
        const float PanReach = 14f, PanRadius = .6f, PanLow = 1.2f;

        Vector3 K(float x, float y, float z) => kitchen.TransformPoint(new Vector3(x, y, z));

        void Fires()
        {
            float t = Time.time;
            // RoyalKitchenFx's own fire (1 calm; up to 2.5 in a roast's flare), or a breath of our own without it
            float hearth = fx != null ? fx.HearthGlow : 1f + .25f * Fbm(t * .8f, 1.3f);
            float pit = fx != null ? fx.PitGlow : 1f + .2f * Fbm(t * .5f, 4.7f);
            float burner = 1f + .12f * Fbm(t * 1.7f, 7.1f);

            // hotter is yellower: a flare takes the hearth from a calm ~1900 K to ~2300 K
            Color hearthSrgb = Blackbody(Mathf.Lerp(calmKelvin, flareKelvin, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 2.5f, hearth))));
            Color pitSrgb = Blackbody(pitKelvin + 150f * (pit - 1f));
            Color burnerSrgb = Blackbody(burnerKelvin);

            float hx0 = B.WestX0 + .3f, hx1 = B.LandingX0 - .3f, hz = (B.MantleZ0 + B.MantleZ1) * .5f;
            SetLine(0, K(hx0, HearthY, hz), K(hx1, HearthY, hz), HearthReach, HearthRadius, hearthSrgb.linear * (hearthPerMetre * hearth));
            float px = (B.PitX0 + B.PitX1) * .5f;
            SetLine(1, K(px, PitY, B.HobZ0 + 3f - 1.6f), K(px, PitY, B.HobZ1 - 1f + 1.6f), PitReach, PitRadius, pitSrgb.linear * (pitPerMetre * pit));
            float by = B.HobY + .8f;
            SetLine(2, K(BurnerX, by, B.HobZ0 + 4f - 1.7f), K(BurnerX, by, B.HobZ0 + 28f + 1.7f), BurnerReach, BurnerRadius, burnerSrgb.linear * (burnerPerMetre * burner));

            for (int i = 0; i < 3; i++)
            {
                var light = fx != null && i < fx.PanLights.Count ? fx.PanLights[i] : null;
                Vector3 at = light != null ? light.transform.position : K(T.PanX, B.HobY + 1f, T.PanZ[i]);
                // the FX's pan light over its low flame (1 low, about 5 at a toss's warning), its colour warming as it rises
                float glow = fx != null ? fx.PanGlow(i) : 1f;
                Color panSrgb = Blackbody(Mathf.Lerp(burnerKelvin, flareKelvin, Mathf.InverseLerp(1f, 5f, glow)));
                point[i] = new Vector4(at.x, at.y, at.z, PanReach);
                Color c = panSrgb.linear * (PanLow * glow * panScale);
                pointColor[i] = new Vector4(c.r, c.g, c.b, PanRadius);
                if (light != null) light.color = panSrgb;
            }

            // The FX's point lights - what the pawns and the grey box (URP Lit) see - in the same colour, and as strong and
            // far-reaching as the line the models see: at 20 m from the hearth's middle the line gives
            // I (2 atan(20 / 20)) / 20 = .079 I, four 7-strong points at 10 m spacing 4 x 7 / ~500 = .056 x window - so
            // about 8 times the strength with a 40 m reach (its window ~.85 there) puts the pawns in the models' light.
            // From the strength the FX gives the light this frame (WantedOf), never from what is on it: nothing piles up.
            if (fx != null)
            {
                foreach (var l in fx.HearthLights) Pawn(l, hearthSrgb, pawnHearthScale, pawnHearthReach);
                foreach (var l in fx.PitLights) Pawn(l, pitSrgb, pawnPitScale, pawnPitReach);
            }
            smokeLit = smoke.linear * (.75f + .25f * hearth);
        }

        Color smokeLit;

        void Pawn(Light l, Color srgb, float scale, float reach)
        {
            if (l == null) return;
            l.color = srgb;
            l.intensity = fx.WantedOf(l) * scale;
            l.range = reach;
        }

        void SetLine(int i, Vector3 a, Vector3 b, float reach, float radius, Color c)
        {
            lineA[i] = new Vector4(a.x, a.y, a.z, reach);
            lineB[i] = new Vector4(b.x, b.y, b.z, radius);
            lineColor[i] = new Vector4(c.r, c.g, c.b, fireWrap);
        }

        void Upload()
        {
            Shader.SetGlobalVectorArray(LineAId, lineA);
            Shader.SetGlobalVectorArray(LineBId, lineB);
            Shader.SetGlobalVectorArray(LineColorId, lineColor);
            Shader.SetGlobalVectorArray(PointId, point);
            Shader.SetGlobalVectorArray(PointColorId, pointColor);
            Shader.SetGlobalVectorArray(WinAId, winA);
            Shader.SetGlobalVectorArray(WinBId, winB);
            Shader.SetGlobalVectorArray(WinNId, winN);
            Color day = Blackbody(windowKelvin).linear * windowPerMetre;
            Shader.SetGlobalVector(WinColorId, new Vector4(day.r, day.g, day.b, windowWrap));
            Color sky = vault.linear, ground = floorBounce.linear;
            Shader.SetGlobalVector(SkyId, new Vector4(sky.r, sky.g, sky.b, exposure));
            Shader.SetGlobalVector(GroundId, new Vector4(ground.r, ground.g, ground.b, specular));
            Shader.SetGlobalVector(SmokeId, new Vector4(smokeLit.r, smokeLit.g, smokeLit.b, smokeDensity));
            float top = kitchen.TransformPoint(new Vector3(0f, smokeTop, 0f)).y;
            Shader.SetGlobalVector(SmokeLayerId, new Vector4(top, 1f / Mathf.Max(.5f, smokeScale), smokeRay, 0f));
            if (glowMaterial != null) glowMaterial.color = Blackbody(windowKelvin) * windowGlow;   // HDR: past 1, so the bloom takes it a little
        }

        // ------------------------------------------------------------------ the windows

        // Each wall's row (rk_walls.py RUNS: one window in each bay's middle; Blender x, y = Unity x, z): the first and the
        // last window's middle on the wall's face, how many, and the wall's normal into the room.
        static readonly (Vector3 first, Vector3 last, int count, Vector3 inward)[] Rows =
        {
            (new Vector3(47.55f, 0f, 0f), new Vector3(11.95f, 0f, 0f), 5, Vector3.forward),     // south wall, east of the door
            (new Vector3(-12.58f, 0f, 0f), new Vector3(-32.92f, 0f, 0f), 3, Vector3.forward),   // south wall, west of it
            (new Vector3(-38f, 0f, 4.8f), new Vector3(-38f, 0f, 91.2f), 10, Vector3.right),     // west wall
            (new Vector3(52f, 0f, 107.88f), new Vector3(52f, 0f, 82.27f), 4, Vector3.left),     // east wall, north of the step
            (new Vector3(52f, 0f, 73.66f), new Vector3(52f, 0f, 4.19f), 9, Vector3.left),       // east wall, south of it
            (new Vector3(45f, 0f, 112f), new Vector3(45f, 0f, 112f), 1, Vector3.back),          // K3's north wall
        };
        const float SillTop = 16.7f, Spring = 19.2f, HalfWidth = 1.3f;   // the opening: 2.6 m wide, its round head from 19.2
        const float WindowMidY = 18.4f, IntoRoom = .5f, GlowDepth = .2f;  // glow between the grate (.04) and the dark core (.35)

        GameObject glowObject;
        Mesh glowMesh;
        Material glowMaterial;

        string Windows()
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            int count = 0;
            for (int r = 0; r < Rows.Length; r++)
            {
                var row = Rows[r];
                Vector3 along = row.count > 1 ? (row.last - row.first).normalized : Vector3.Cross(Vector3.up, row.inward).normalized;
                // the row as one line of light half a metre into the room, from the first window's outer edge to the last's;
                // the share of it that is open (the rest is wall) scales it
                Vector3 a = row.first - along * HalfWidth + row.inward * IntoRoom, b = row.last + along * HalfWidth + row.inward * IntoRoom;
                float length = Vector3.Distance(a, b);
                Vector3 wa = K(a.x, WindowMidY, a.z), wb = K(b.x, WindowMidY, b.z), n = kitchen.TransformDirection(row.inward).normalized;
                winA[r] = new Vector4(wa.x, wa.y, wa.z, windowReach);
                winB[r] = new Vector4(wb.x, wb.y, wb.z, Mathf.Clamp01(row.count * 2f * HalfWidth / Mathf.Max(length, .01f)));
                winN[r] = new Vector4(n.x, n.y, n.z, 0f);
                for (int i = 0; i < row.count; i++)
                {
                    Vector3 c = row.count > 1 ? Vector3.Lerp(row.first, row.last, i / (float)(row.count - 1)) : row.first;
                    Arch(vertices, triangles, c - row.inward * GlowDepth, along);
                    count++;
                }
            }
            glowMesh = new Mesh { name = "RK window glow (light)" };
            glowMesh.SetVertices(vertices);
            glowMesh.SetTriangles(triangles, 0);
            glowMesh.RecalculateNormals();
            glowMesh.RecalculateBounds();
            var unlit = LitMaterials.Unlit;
            if (unlit == null) return " · 창 " + count + "개 빛";
            glowObject = new GameObject("RK window glow (light)");
            glowObject.transform.SetParent(kitchen, false);
            glowObject.AddComponent<MeshFilter>().sharedMesh = glowMesh;
            var mr = glowObject.AddComponent<MeshRenderer>();
            glowMaterial = new Material(unlit) { name = "RK window glow (light)", hideFlags = HideFlags.DontSave };
            glowMaterial.color = Blackbody(windowKelvin) * windowGlow;
            if (glowMaterial.HasProperty("_Cull")) glowMaterial.SetFloat("_Cull", 0f);   // both faces: either winding shows
            mr.sharedMaterial = glowMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return " · 창 " + count + "개 빛 (6줄)";
        }

        // One window's opening as a flat shape in the wall (kitchen frame, its foot's middle at `c`): the straight sides from
        // the sill's top to the spring, then the round head as a fan of 10 steps.
        static void Arch(List<Vector3> v, List<int> tri, Vector3 c, Vector3 along)
        {
            int first = v.Count;
            v.Add(new Vector3(c.x, SillTop, c.z) - along * HalfWidth);
            v.Add(new Vector3(c.x, SillTop, c.z) + along * HalfWidth);
            const int steps = 10;
            for (int s = 0; s <= steps; s++)
            {
                float a = Mathf.PI * s / steps;   // 0 the right spring, pi the left
                v.Add(new Vector3(c.x, Spring + HalfWidth * Mathf.Sin(a), c.z) + along * (HalfWidth * Mathf.Cos(a)));
            }
            // a convex outline: a fan from its first corner
            int corners = 2 + steps + 1;
            for (int k = 1; k + 1 < corners; k++)
            {
                tri.Add(first);
                tri.Add(first + k);
                tri.Add(first + k + 1);
            }
        }

        void DestroyWindows()
        {
            if (glowObject != null) Destroy(glowObject);
            if (glowMesh != null) Destroy(glowMesh);
            if (glowMaterial != null) Destroy(glowMaterial);
        }

        // ------------------------------------------------------------------ the math

        // A blackbody's colour at `kelvin` (Tanner Helland's fit to Mitchell Charity's table, 1000 - 40000 K), sRGB 0..1 with
        // its largest channel at 1: candle and fire ~1700 - 2300 K deep orange to yellow, overcast daylight ~6500 K white,
        // north sky ~9000 K a cool blue-white.
        public static Color Blackbody(float kelvin)
        {
            float t = Mathf.Clamp(kelvin, 1000f, 40000f) / 100f;
            float r = t <= 66f ? 255f : 329.698727446f * Mathf.Pow(t - 60f, -.1332047592f);
            float g = t <= 66f ? 99.4708025861f * Mathf.Log(t) - 161.1195681661f : 288.1221695283f * Mathf.Pow(t - 60f, -.0755148492f);
            float b = t >= 66f ? 255f : t <= 19f ? 0f : 138.5177312231f * Mathf.Log(t - 10f) - 305.0447927307f;
            return new Color(Mathf.Clamp01(r / 255f), Mathf.Clamp01(g / 255f), Mathf.Clamp01(b / 255f), 1f);
        }

        // Fractal Brownian motion: three octaves of Perlin noise, each twice the frequency and half the amplitude of the
        // last (sum 0.5^k (2 noise(2^k t) - 1) / sum 0.5^k), -1 .. 1 - a fire's slow swell with its quicker flicker on top.
        static float Fbm(float t, float seed)
        {
            float sum = 0f, amplitude = 1f, frequency = 1f, norm = 0f;
            for (int k = 0; k < 3; k++)
            {
                sum += amplitude * (Mathf.PerlinNoise(t * frequency, seed + 17.3f * k) - .5f) * 2f;
                norm += amplitude;
                amplitude *= .5f;
                frequency *= 2f;
            }
            return sum / norm;
        }
    }
}
