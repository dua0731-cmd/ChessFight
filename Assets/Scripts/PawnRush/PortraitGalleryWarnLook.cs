using System.Collections.Generic;
using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.PawnRush
{
    // The portrait gallery's one look for a warning (pg-shell 2026-12-13; the user, with two Unity pictures - the red eye
    // beams on the servants' stair and a G5 board painted flat pink: "이런 예고 그래픽 좋게만들고 바닥 길 안내 대연회장이랑
    // 같이 데칼로 해", PLAN.md 2 '예고 그래픽 · 바닥 길 안내 데칼'). Before it a warned model was painted one flat colour
    // (its own materials swapped for the grey box's warning material), grain and all gone. Now:
    //  - the model keeps its materials' grain (wood, iron, paint): copies of them are warmed toward the warning's red-orange
    //    (the base colour multiplied, emission added - the copies are made once and swapped in only while it warns);
    //  - its edges glow (Resources/PortraitGallery/Fx/PG Warn Rim: the same mesh drawn over it, a hair out along the
    //    normals, bright where the surface turns from the eye, HDR so the bloom takes it - clear from across the hall);
    //  - it pulses, faster as the move comes nearer (urgency 0 .. 1: about one beat a second to six), each target with its
    //    own beat so a changing pace never jumps;
    //  - where it is the floor that is dangerous, a soft-edged glowing decal lies on it (Floor: URP DecalProjector with
    //    Resources/PortraitGallery/Fx/PG Glow Decal, an emissive copy of URP's decal graph - it follows steps and slopes).
    // When and how much is the caller's (each device's own clock and judgement, unchanged); this is how it looks.
    //
    //   PortraitGalleryWarnLook.Set(renderers, k01, urgency)       models: k01 0 off .. 1 full, urgency 0 .. 1 (move near)
    //   var f = PortraitGalleryWarnLook.Floor(parent, centre, size, forward, round)   a floor patch, made once (off)
    //   PortraitGalleryWarnLook.Set(f, k01, urgency)               the patch, the same way
    public static class PortraitGalleryWarnLook
    {
        // Off: the zones keep their old warnings (a switch for before / after pictures)
        public static bool Enabled = true;
        public static readonly Color Hot = new Color(1f, .36f, .1f);              // the warning's red-orange
        const float Warm = .55f;                                                   // how far the base colour goes toward it
        const float GlowLow = .25f, GlowHigh = .9f;                                // emission at the pulse's low and high
        const float RimLow = 1.4f, RimHigh = 3.2f;                                 // rim brightness (HDR)
        const float BeatSlow = 1.1f, BeatFast = 6f;                                // beats a second at urgency 0 and 1
        const float FloorDraw = 45f;                                               // m: a floor patch further off is not drawn

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color"),
                            EmissionId = Shader.PropertyToID("_EmissionColor"), RimColorId = Shader.PropertyToID("_Color");

        // ------------------------------------------------------------------ the pulse

        sealed class Beat { public float phase; public int frame = -1; }
        static readonly Dictionary<object, Beat> beats = new Dictionary<object, Beat>();

        // 0 .. 1, a smooth beat for `key`, its pace from `urgency` (kept once a frame however often it is asked)
        public static float Pulse(object key, float urgency)
        {
            if (!beats.TryGetValue(key, out var b)) beats[key] = b = new Beat();
            if (b.frame != Time.frameCount)
            {
                b.frame = Time.frameCount;
                float rate = Mathf.Lerp(BeatSlow, BeatFast, urgency * urgency);
                b.phase = Mathf.Repeat(b.phase + rate * Time.deltaTime, 1f);
            }
            float s = .5f - .5f * Mathf.Cos(b.phase * Mathf.PI * 2f);
            return s * s * (3f - 2f * s);
        }

        // ------------------------------------------------------------------ models

        sealed class Look
        {
            public Material[] own, warm;
            public Color[] baseColor;
            public int[] baseId;
            public GameObject rim;
            public Material rimMaterial;
            public bool on;
        }

        static readonly Dictionary<Renderer, Look> looks = new Dictionary<Renderer, Look>();
        static Material rimSource;

        public static void Set(IList<Renderer> renderers, float k01, float urgency)
        {
            if (renderers == null) return;
            float k = Mathf.Clamp01(k01);
            float p = k > 0f ? Pulse(renderers, Mathf.Clamp01(urgency)) : 0f;
            for (int i = 0; i < renderers.Count; i++)
                if (renderers[i] != null) Set(renderers[i], k, p);
        }

        static void Set(Renderer r, float k, float p)
        {
            if (k <= .001f)
            {
                if (looks.TryGetValue(r, out var off) && off.on)
                {
                    r.sharedMaterials = off.own;
                    if (off.rim != null) off.rim.SetActive(false);
                    off.on = false;
                }
                return;
            }
            var l = Get(r);
            if (!l.on)
            {
                r.sharedMaterials = l.warm;
                if (l.rim != null) l.rim.SetActive(true);
                l.on = true;
            }
            float glow = Mathf.Lerp(GlowLow, GlowHigh, p) * k;
            for (int i = 0; i < l.warm.Length; i++)
            {
                var m = l.warm[i];
                if (m == null) continue;
                if (l.baseId[i] != 0)
                {
                    var c = l.baseColor[i];
                    m.SetColor(l.baseId[i], Color.Lerp(c, c * Hot, Warm * k));
                }
                if (m.HasProperty(EmissionId)) m.SetColor(EmissionId, Hot * glow);
            }
            if (l.rimMaterial != null) l.rimMaterial.SetColor(RimColorId, Hot * Mathf.Lerp(RimLow, RimHigh, p) * k);
        }

        static Look Get(Renderer r)
        {
            if (looks.TryGetValue(r, out var l)) return l;
            var own = r.sharedMaterials;
            l = new Look { own = own, warm = new Material[own.Length], baseColor = new Color[own.Length], baseId = new int[own.Length] };
            for (int i = 0; i < own.Length; i++)
            {
                if (own[i] == null) continue;
                var m = new Material(own[i]) { name = own[i].name + " (warning)" };
                if (m.HasProperty(EmissionId))
                {
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                int id = m.HasProperty(BaseColorId) ? BaseColorId : m.HasProperty(ColorId) ? ColorId : 0;
                l.baseId[i] = id;
                l.baseColor[i] = id != 0 ? m.GetColor(id) : Color.white;
                l.warm[i] = m;
            }
            // the rim: the renderer's own mesh again, every submesh, under it (it moves, turns and hides with it)
            if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
            {
                if (rimSource == null) rimSource = Resources.Load<Material>("PortraitGallery/Fx/PG Warn Rim");
                if (rimSource != null)
                {
                    var go = new GameObject(r.name + " (warning rim)");
                    go.transform.SetParent(r.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    l.rimMaterial = new Material(rimSource) { name = "PG warn rim (" + r.name + ")" };
                    var mats = new Material[Mathf.Max(1, mf.sharedMesh.subMeshCount)];
                    for (int i = 0; i < mats.Length; i++) mats[i] = l.rimMaterial;
                    mr.sharedMaterials = mats;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                    mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                    go.SetActive(false);
                    l.rim = go;
                }
            }
            looks[r] = l;
            return l;
        }

        // ------------------------------------------------------------------ the floor

        // A soft-edged glowing patch on the floor (or a step, a slope): made once, off until Set.
        public sealed class WarnFloor
        {
            internal Component projector;
            internal float size;
        }

        static Material decalSource;
        static Texture2D roundTexture, squareTexture;

        // `centre` on the floor (world), `size` (x across, y along `forward`, metres), `round` a disc instead of a rounded
        // square. The projector reaches 0.6 m above and below the centre, so steps and slopes under it take it.
        public static WarnFloor Floor(Transform parent, Vector3 centre, Vector2 size, Vector3 forward, bool round = false, string name = "PG warning floor")
        {
            var f = new WarnFloor { size = Mathf.Max(size.x, size.y) };
#if CF_URP
            if (decalSource == null) decalSource = Resources.Load<Material>("PortraitGallery/Fx/PG Glow Decal");
            if (decalSource == null) { Debug.LogWarning("[초상화 회랑 예고] 데칼 재질이 없습니다: PortraitGallery/Fx/PG Glow Decal"); return f; }
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            Vector3 along = Vector3.ProjectOnPlane(forward, Vector3.up);
            if (along.sqrMagnitude < 1e-6f) along = Vector3.forward;
            go.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(Vector3.down, along.normalized));
            var d = go.AddComponent<DecalProjector>();
            var m = new Material(decalSource) { name = name };
            m.SetTexture("Base_Map", round ? Round() : Square());
            d.material = m;
            d.pivot = Vector3.zero;
            d.size = new Vector3(size.x, size.y, 1.2f);
            d.drawDistance = FloorDraw;
            d.fadeScale = .85f;
            d.startAngleFade = 50f;
            d.endAngleFade = 75f;
            d.fadeFactor = 0f;
            d.enabled = false;
            f.projector = d;
#endif
            return f;
        }

        public static void Set(WarnFloor f, float k01, float urgency)
        {
#if CF_URP
            if (f == null || !(f.projector is DecalProjector d) || d == null) return;
            float k = Mathf.Clamp01(k01);
            if (k <= .001f) { if (d.enabled) d.enabled = false; return; }
            if (!d.enabled) d.enabled = true;
            float p = Pulse(f, Mathf.Clamp01(urgency));
            d.fadeFactor = k * Mathf.Lerp(.45f, 1f, p);
#endif
        }

        // the patch's pictures: red-orange, a soft edge, a brighter band just inside it and a faint fill (LDR: the decal's
        // emission is its colour)
        static Texture2D Round() => roundTexture != null ? roundTexture : roundTexture = Patch(true);
        static Texture2D Square() => squareTexture != null ? squareTexture : squareTexture = Patch(false);

        static Texture2D Patch(bool round)
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = round ? "PG warning disc" : "PG warning patch" };
            var px = new Color32[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float x = (i + .5f) / n * 2f - 1f, y = (j + .5f) / n * 2f - 1f;
                    float d;   // 0 at the middle, 1 at the edge
                    if (round) d = Mathf.Sqrt(x * x + y * y);
                    else
                    {
                        // a square with corners rounded 0.3 of the half-width
                        float qx = Mathf.Abs(x) - .7f, qy = Mathf.Abs(y) - .7f;
                        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
                        d = .7f + Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f);
                    }
                    float edge = 1f - Smooth(.86f, 1f, d);                  // soft outer edge
                    float band = Mathf.Exp(-Mathf.Pow((d - .8f) / .07f, 2f)); // the bright band inside it
                    float a = edge * (.22f + .78f * band);
                    var c = Color.Lerp(Hot, new Color(1f, .72f, .38f), band * .45f);
                    px[j * n + i] = new Color(c.r, c.g, c.b, a);
                }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        // ------------------------------------------------------------------ a lit pool (not a warning)
        // A soft glowing patch on the floor in any colour, for light falling on it (the eye beams' lit stretch). One
        // projector, made once; `level` 0 .. 1 each frame (0 turns it off). The colour is the texture's, cached per colour.
        public sealed class FloorPool { internal Component projector; }
        static readonly Dictionary<Color32, Texture2D> poolTextures = new Dictionary<Color32, Texture2D>();

        public static FloorPool Pool(Transform parent, Vector3 centre, Vector2 size, Vector3 forward, Color color, bool round = false,
                                     string name = "PG lit pool")
        {
            var pool = new FloorPool();
#if CF_URP
            var f = Floor(parent, centre, size, forward, round, name);
            if (!(f.projector is DecalProjector d) || d == null) return pool;
            Color32 key = color;
            if (!poolTextures.TryGetValue(key, out var tex) || tex == null) poolTextures[key] = tex = PoolTexture(color, round);
            d.material.SetTexture("Base_Map", tex);
            pool.projector = d;
#endif
            return pool;
        }

        public static void Set(FloorPool pool, float level)
        {
#if CF_URP
            if (pool == null || !(pool.projector is DecalProjector d) || d == null) return;
            float k = Mathf.Clamp01(level);
            if (k <= .001f) { if (d.enabled) d.enabled = false; return; }
            if (!d.enabled) d.enabled = true;
            d.fadeFactor = k;
#endif
        }

        // the colour throughout, the shape in alpha only: full in the middle, a long soft fall to the edge
        static Texture2D PoolTexture(Color color, bool round)
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "PG lit pool" };
            var px = new Color32[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float x = (i + .5f) / n * 2f - 1f, y = (j + .5f) / n * 2f - 1f;
                    float d = round ? Mathf.Sqrt(x * x + y * y) : Mathf.Max(Mathf.Abs(x), Mathf.Abs(y) * .98f + Mathf.Abs(x) * .02f);
                    px[j * n + i] = new Color(color.r, color.g, color.b, 1f - Smooth(.35f, 1f, d));
                }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        static float Smooth(float a, float b, float x)
        {
            float u = Mathf.Clamp01((x - a) / (b - a));
            return u * u * (3f - 2f * u);
        }
    }
}
