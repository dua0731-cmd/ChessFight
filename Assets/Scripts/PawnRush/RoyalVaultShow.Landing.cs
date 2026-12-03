using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using R = ChessFight.Network.RoyalVaultRules;
using N = ChessFight.PawnRush.RoyalVaultBuilder.Names;

namespace ChessFight.PawnRush
{
    // FX doc R1, L7 - L9.
    //   R1  the gold landing rims gone (the user 12-01: "사진에서 보이는 금색 테두리는 없애고 다른 연출을 진행한다"): the coin
    //       stacks' "Cue coin rim W1..E4", the bridge coins' "Cue bridge coin n rim" and the scale pans' "Cue scale pan rim"
    //       stop drawing; in their place, riding the same thing they rode, a faint warm pool of light on the top, slowly
    //       breathing - still "land here", without the yellow ring. (The design review: no rising dust - the steam warnings'
    //       language - and no real light on fifteen tops.) R990 (the user 12-02: "초반 구간 동전 별빛을 원모양으로 되어
    //       있는데 그거 말고 다른 연출"): no more six stars orbiting in a ring - four sparkles per top that each pop up at a
    //       random spot of the face (grow, half a turn, gone in about 0.6 s), rest a moment and pop somewhere else, so the
    //       face twinkles like a heap of new coins catching the light, with no shape to it.
    //   L7  rare white glints on the gold that is never walked on (hall trim, gantries, the mint's chests and bars, the
    //       forecourt's rails and lanterns), at most eight a second for the whole hall.
    //   L8  the three gem pendulums glow from inside, facet by facet (12-02: a brightness of its own on each facet that
    //       moves with the camera's bearing, see Gems) and their facets catch a glint now and then (no gem lights: a red
    //       or green light sweeping the way would read as a cue).
    //   L9  a small real light on the largest signals only - the door's three (R990: the bridge coins' and the wind walls'
    //       went out with their lamps, Vents.cs Q1) - its colour the lamp's state (green Go, red Warn/Stop, off when the lamp
    //       is).
    public sealed partial class RoyalVaultShow
    {
        sealed class Landing { public Transform orbit, pool; public float radius, phase; public List<Sparkle> stars; }
        sealed class Sparkle { public Transform t; public float start, length, size, turn; }

        const int SparklesPerTop = 4;
        sealed class LampLight { public VaultCue cue; public Light light; public Renderer shown; }

        readonly List<Landing> landings = new List<Landing>();
        readonly List<Vector3> glintSpots = new List<Vector3>();
        readonly List<Renderer> gemStones = new List<Renderer>();
        readonly List<LampLight> lampLights = new List<LampLight>();
        float glintClock, gemGlintAt;
        static readonly string[] NotGlinted = { "floor", "slab", "stack", "landing", "pan", "tile", "ramp", "bridge", "coin_field", "drawer", "carpet", "terrace" };

        int SetupLanding()
        {
            int n = 0;
            var starMat = Additive(starTex, new Color(1f, .965f, .878f) * 2.2f);
            var poolMat = Additive(dotTex, new Color(1f, .945f, .812f) * .18f);
            foreach (var m in new[] { starMat, poolMat })
                if (m != null && m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            foreach (var rim in Rims())
            {
                var rs = rim.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0) continue;
                var centre = rim.position;   // the rim's group sits on its centre (the rest pair's lost segments would pull an average)
                float top = float.MinValue;
                foreach (var r in rs) top = Mathf.Max(top, r.bounds.max.y);
                float radius = 0f;
                foreach (var r in rs)
                {
                    var d = r.bounds.center - centre;
                    radius = Mathf.Max(radius, new Vector2(d.x, d.z).magnitude);
                }
                foreach (var r in rs) r.enabled = false;
                var host = rim.parent != null ? rim.parent : rim;
                var at = new Vector3(centre.x, top + .02f, centre.z);
                var orbit = new GameObject("Landing glow").transform;
                orbit.SetParent(host, true);
                orbit.position = at;
                orbit.rotation = frame.rotation;
                var land = new Landing { orbit = orbit, radius = Mathf.Max(.3f, radius), phase = Random.Range(0f, 6.3f), stars = new List<Sparkle>() };
                if (Sparkles && poolMat != null)
                {
                    land.pool = Quad("Landing pool", orbit, poolMat);
                    land.pool.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    land.pool.localScale = Vector3.one * radius * 2.1f;
                }
                if (Sparkles && starMat != null)
                    for (int i = 0; i < SparklesPerTop; i++)
                    {
                        var star = Quad("Landing sparkle", orbit, starMat);
                        star.localScale = Vector3.zero;
                        // the first pops spread over the first two seconds, so the tops do not twinkle in step
                        land.stars.Add(new Sparkle { t = star, start = Time.time + Random.Range(0f, 2f), length = 0f });
                    }
                landings.Add(land);
                n++;
            }
            GlintSpots();
            Gems();
            Lamps();
            return n + glintSpots.Count + gemStones.Count + lampLights.Count;
        }

        IEnumerable<Transform> Rims()
        {
            foreach (string side in new[] { "W", "E" })
                for (int k = 1; k <= 8; k++)
                {
                    var t = Find("Cue coin rim " + side + k);
                    if (t != null) yield return t;
                }
            for (int i = 0; i < R.BridgeCoinCount; i++)
            {
                var t = Find("Cue bridge coin " + (i + 1) + " rim");
                if (t != null) yield return t;
            }
            foreach (string pan in new[] { "SW", "SE", "NW", "NE" })
            {
                var t = Find("Cue scale pan rim " + pan);
                if (t != null) yield return t;
            }
        }

        Transform Quad(string name, Transform parent, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go.transform;
        }

        // Points on the still gold nobody walks on, where the glints may come.
        void GlintSpots()
        {
            var rng = new System.Random(4242);
            foreach (var mr in GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!mr.enabled || mr.GetComponentInParent<Obstacle>() != null) continue;
                bool model = false;
                for (var p = mr.transform; p != null && p != transform; p = p.parent)
                    if (p.name.EndsWith(" (model)")) { model = true; break; }
                if (!model) continue;
                bool goldMat = false;
                foreach (var m in mr.sharedMaterials)
                    if (m != null && m.name.StartsWith("RV_Gold")) { goldMat = true; break; }
                if (!goldMat) continue;
                string lower = mr.name.ToLowerInvariant();
                bool skip = false;
                foreach (var s in NotGlinted)
                    if (lower.Contains(s)) { skip = true; break; }
                if (skip || !mr.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                var mesh = mf.sharedMesh;
                var v = mesh.vertices;
                var t = mesh.triangles;
                if (t.Length < 3) continue;
                var m4 = mr.transform.localToWorldMatrix;
                for (int i = 0; i < 12 && glintSpots.Count < 600; i++)
                {
                    int tri = rng.Next(t.Length / 3) * 3;
                    float a = (float)rng.NextDouble(), b = (float)rng.NextDouble();
                    if (a + b > 1f) { a = 1f - a; b = 1f - b; }
                    var p = v[t[tri]] + (v[t[tri + 1]] - v[t[tri]]) * a + (v[t[tri + 2]] - v[t[tri]]) * b;
                    var w = m4.MultiplyPoint3x4(p);
                    if (Local(w).y > RoyalVaultDressing.CutY + 1f) glintSpots.Add(w);
                }
            }
        }

        // L8 (12-02, the user: "보석빛이 보석 처럼 안보여" - one flat HDR 1.7 colour over the whole stone hid every facet and
        // read as a lit slab): each facet (the stone's coplanar faces) gets a brightness of its own from FacetTex - most
        // dim, some mid, a few bright, a rare dark one - through the stone's own UVs, laid on the base colour and the
        // emission alike; GemLate slides that texture with the camera's direction round the stone, so the bright facets
        // move as you pass, the way a cut stone's do. The body keeps its deep colour; only the bright facets bloom.
        // diamond (12-02, second look): its few big octahedron faces mirrored the balustrade and, held to the dim row,
        // read as a glass pane - it lights every facet from the full strip, with a little fire (blue, rose, straw) in
        // its own strip, a softer mirror and nearly opaque.
        // ruby (12-02, third look - the user: "입체감이 부족해"): its crown is one inset-and-poked face to the front, so the
        // facet strip left it a flat red pane round a small pyramid; it wears the brilliant's face too (cut), whose
        // light falls off from the middle to the girdle, over its own facets' light.
        static readonly (string mat, Color tint, float glow, float alpha, bool fire, bool cut, float smooth)[] GemLooks =
        {
            ("RV_Ruby", new Color(1f, .06f, .13f), 1.6f, 1f, false, true, .9f),
            ("RV_Emerald", new Color(.08f, .95f, .38f), 1.4f, 1f, false, false, .96f),
            ("RV_Diamond", new Color(.9f, .95f, 1f), 1.45f, .97f, true, true, .55f),   // glow 1.7 blew its front face white
        };
        const int FacetBins = 64;
        readonly List<(Material mat, Transform stone, float phase)> gemFacets = new List<(Material, Transform, float)>();
        readonly HashSet<Material> brilliant = new HashSet<Material>();
        Texture2D facetTex, fireTex;

        void Gems()
        {
            facetTex = FacetTexture(false);
            fireTex = BrilliantTexture();
            made.Add(facetTex);
            made.Add(fireTex);
            var glow = new Dictionary<string, Material>();
            for (int i = 0; i < R.GemCount; i++)
            {
                var root = Find(N.Gem(i));
                if (root == null) continue;
                foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                {
                    if (!r.enabled || r is TrailRenderer) continue;
                    var shared = r.sharedMaterials;
                    var gemSubs = new List<int>();
                    bool fire = false;
                    for (int k = 0; k < shared.Length; k++)
                    {
                        if (shared[k] == null) continue;
                        foreach (var look in GemLooks)
                        {
                            if (!shared[k].name.StartsWith(look.mat)) continue;
                            if (!glow.TryGetValue(look.mat, out var m))
                            {
                                m = new Material(shared[k]) { name = look.mat + " (vault facets)" };
                                var body = shared[k].GetColor("_BaseColor");
                                // the deep body a little lighter so the dim facets still read as the stone's colour
                                var deep = look.fire ? look.tint * .3f      // the diamond: a dark slate body, the facets do the light
                                                     : Color.Lerp(body, look.tint * .45f, .5f);
                                deep.a = look.alpha;
                                m.SetColor("_BaseColor", deep);
                                var strip = look.cut ? fireTex : facetTex;
                                if (look.cut) brilliant.Add(m);
                                m.SetTexture("_BaseMap", strip);
                                m.SetTexture("_EmissionMap", strip);
                                LitMaterials.SetEmission(m, look.tint * look.glow);
                                m.SetFloat("_Smoothness", look.smooth);
                                made.Add(m);
                                glow[look.mat] = m;
                                gemFacets.Add((m, root.Find(N.GemStone) ?? r.transform, i * 1.7f));
                            }
                            shared[k] = m;
                            gemSubs.Add(k);
                            fire |= look.cut;
                        }
                    }
                    if (gemSubs.Count == 0) continue;
                    if (r.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null && filter.sharedMesh.isReadable)
                    {
                        var faceted = FacetMesh(filter.sharedMesh, gemSubs, i, !fire);
                        if (faceted != null) { made.Add(faceted); filter.sharedMesh = faceted; }
                    }
                    r.sharedMaterials = shared;
                    gemStones.Add(r);
                }
            }
        }

        // A 64 x 1 strip of facet brightnesses (point filtered, repeating): a few nearly dark (.08 - .14), two in five dim
        // (.25 - .4), a third mid (.5 - .75), one in seven bright (.95 - 1) - the same strip every run.
        static readonly float[] FacetLevels = MakeFacetLevels();

        static float[] MakeFacetLevels()
        {
            var rng = new System.Random(20261202);
            var levels = new float[FacetBins];
            for (int i = 0; i < FacetBins; i++)
            {
                double u = rng.NextDouble();
                levels[i] = u < .06 ? .08f + (float)rng.NextDouble() * .06f
                          : u < .46 ? .25f + (float)rng.NextDouble() * .15f
                          : u < .86 ? .5f + (float)rng.NextDouble() * .25f
                          : .95f + (float)rng.NextDouble() * .05f;
            }
            return levels;
        }

        static Texture2D FacetTexture(bool fire)
        {
            // row 0 the levels; row 1 (the big facets) the same squeezed into .25 - .6, so sliding never lights them full
            var tex = new Texture2D(FacetBins, 2, TextureFormat.RGBA32, false, false)
            {
                name = "RV gem facets", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat,
            };
            var px = new Color32[FacetBins * 2];
            for (int i = 0; i < FacetBins; i++)
            {
                float big = .25f + (FacetLevels[i] - .08f) / .92f * .35f;
                var hue = fire ? FireHues[i % FireHues.Length] : Color.white;
                var full = hue * FacetLevels[i];
                var held = hue * big;
                px[i] = new Color32(Byte(full.r), Byte(full.g), Byte(full.b), 255);
                px[FacetBins + i] = new Color32(Byte(held.r), Byte(held.g), Byte(held.b), 255);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            if (fire) tex.name = "RV gem facets (fire)";
            return tex;
        }

        // The diamond's face (12-02): a brilliant seen from above, 256 x 512 - two of the same cut one over the other, each
        // with its own facets lit (GemLate flips between them): an octagonal table in the middle, eight star facets round
        // it, sixteen kites and thirty-two girdle facets out to the edge, each a brightness of its own and a touch of fire,
        // dark lines on the facet edges. Bilinear, clamped.
        static Texture2D BrilliantTexture()
        {
            const int W = 256;
            var tex = new Texture2D(W, W * 2, TextureFormat.RGBA32, false, false)
            {
                name = "RV gem brilliant", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color32[W * W * 2];
            var rng = new System.Random(20261203);
            for (int half = 0; half < 2; half++)
            {
                var star = new float[8]; var kite = new float[16]; var girdle = new float[32];
                float table = .55f + (float)rng.NextDouble() * .3f;
                for (int i = 0; i < 8; i++) star[i] = Level(rng);
                for (int i = 0; i < 16; i++) kite[i] = Level(rng);
                for (int i = 0; i < 32; i++) girdle[i] = Level(rng);
                for (int y = 0; y < W; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float dx = (x + .5f) / W - .5f, dy = (y + .5f) / W - .5f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;               // 1 at the face's edge
                        float a = (Mathf.Atan2(dy, dx) / (2f * Mathf.PI) + 1f) % 1f;  // 0..1 round
                        // the table an octagon (its flat sides at the eighths)
                        float oct = r * Mathf.Cos((a * 8f % 1f - .5f) * Mathf.PI / 4f);
                        float level; int sector; float edge;
                        if (oct < .32f) { level = table; sector = 0; edge = .32f - oct; }
                        else if (r < .6f) { sector = (int)(a * 8f) % 8; level = star[sector]; edge = Mathf.Min(oct - .32f, Mathf.Abs(a * 8f % 1f - .5f) * .3f); }
                        else if (r < .82f) { sector = (int)(a * 16f + .5f) % 16; level = kite[sector]; edge = Mathf.Min(Mathf.Abs(r - .6f), Mathf.Abs((a * 16f + .5f) % 1f - .5f) * .2f); }
                        else { sector = (int)(a * 32f) % 32; level = girdle[sector]; edge = Mathf.Min(Mathf.Abs(r - .82f), Mathf.Abs(a * 32f % 1f - .5f) * .1f); }
                        if (edge < .008f) level *= .35f;                               // the facet edges
                        // depth: light falls off from the middle to the girdle, and a darker band just outside the
                        // table (the pavilion seen through it) - the stone reads as cut deep, not a flat pane
                        level *= Mathf.Lerp(1f, .45f, Mathf.Pow(Mathf.Clamp01(r), 1.4f));
                        if (oct >= .32f && oct < .4f) level *= .6f;
                        // the table white; the rest a faint fire (half way from white to its hue)
                        var hue = sector == 0 && oct < .32f ? Color.white : Color.Lerp(Color.white, FireHues[(sector + half * 3) % FireHues.Length], .5f);
                        var c = hue * level;
                        px[(half * W + y) * W + x] = new Color32(Byte(c.r), Byte(c.g), Byte(c.b), 255);
                    }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        static float Level(System.Random rng)
        {
            double u = rng.NextDouble();
            return u < .15 ? .1f + (float)rng.NextDouble() * .1f
                 : u < .55 ? .3f + (float)rng.NextDouble() * .2f
                 : u < .8 ? .6f + (float)rng.NextDouble() * .2f
                 : .95f + (float)rng.NextDouble() * .05f;
        }

        // the diamond's fire: most facets white, some faintly blue, rose or straw
        static readonly Color[] FireHues =
        {
            Color.white, new Color(.82f, .9f, 1f), Color.white, new Color(1f, .86f, .92f), Color.white, new Color(1f, .97f, .82f),
            Color.white, new Color(.86f, 1f, .95f),
        };

        static byte Byte(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);

        // The stone with every facet on vertices of its own, all of a facet's corners on one spot of FacetTex (chosen by the
        // facet's normal, so the same facet keeps its brightness), in its gem submeshes only; the rest as it was. A big
        // facet (over BigFacet of the stone's face) reads FacetTex's second row, dim to mid only: lit bright it is a flat
        // pane again (the ruby's front, 12-02).
        const float BigFacet = .06f;

        static int FacetKey(Vector3 face, int gem) =>
            Mathf.RoundToInt(face.x * 20f) * 73856093 ^ Mathf.RoundToInt(face.y * 20f) * 19349663
            ^ Mathf.RoundToInt(face.z * 20f) * 83492791 ^ (gem + 1) * 2654435;

        static Mesh FacetMesh(Mesh source, List<int> gemSubs, int gem, bool holdBig)
        {
            var v = source.vertices;
            // each facet's share of the gem faces' area
            var area = new Dictionary<int, float>();
            float total = 0f;
            foreach (int s in gemSubs)
            {
                var t = source.GetTriangles(s);
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    var c = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                    int key = FacetKey(c.normalized, gem);
                    area.TryGetValue(key, out float a);
                    area[key] = a + c.magnitude * .5f;
                    total += c.magnitude * .5f;
                }
            }
            var n = source.normals;
            var uv = source.uv;
            bool hasUv = uv != null && uv.Length == v.Length;
            var outV = new List<Vector3>();
            var outN = new List<Vector3>();
            var outUv = new List<Vector2>();
            // the brilliant (holdBig false: the diamond): its pattern laid flat across the stone's face - the two wide axes
            // of its gem vertices' box, the thin one (its depth) left out
            var box = new Bounds();
            bool first = true;
            foreach (int s in gemSubs)
                foreach (int k in source.GetTriangles(s))
                {
                    if (first) { box = new Bounds(v[k], Vector3.zero); first = false; }
                    else box.Encapsulate(v[k]);
                }
            var size = box.size;
            int thin = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
            int ua = thin == 0 ? 1 : 0, va = thin == 2 ? 1 : 2;
            var subs = new List<int[]>();
            for (int s = 0; s < source.subMeshCount; s++)
            {
                var t = source.GetTriangles(s);
                var nt = new int[t.Length];
                bool gemSub = gemSubs.Contains(s);
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                    var face = Vector3.Cross(b - a, c - a).normalized;
                    // the facet's spot: its normal rounded, hashed (the gem's own seed) into one of FacetBins
                    int key = FacetKey(face, gem);
                    int bin = (key & 0x7fffffff) % FacetBins;
                    bool big = holdBig && gemSub && total > 0f && area.TryGetValue(key, out float share) && share / total > BigFacet;
                    var spot = new Vector2((bin + .5f) / FacetBins, big ? .75f : .25f);
                    for (int k = 0; k < 3; k++)
                    {
                        int src = t[i + k];
                        nt[i + k] = outV.Count;
                        outV.Add(v[src]);
                        outN.Add(n != null && n.Length == v.Length ? n[src] : face);
                        Vector2 at = spot;
                        if (gemSub && !holdBig)
                        {
                            var q = v[src] - box.min;
                            at = new Vector2(q[ua] / Mathf.Max(size[ua], 1e-4f), q[va] / Mathf.Max(size[va], 1e-4f));
                        }
                        outUv.Add(gemSub ? at : hasUv ? uv[src] : Vector2.zero);
                    }
                }
                subs.Add(nt);
            }
            var mesh = new Mesh { name = source.name + " (facets)" };
            if (outV.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(outV);
            mesh.SetNormals(outN);
            mesh.SetUVs(0, outUv);
            mesh.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s, false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        // The facet strip slides with the camera's bearing round each stone (one strip-width per ~70 degrees) and a slow
        // drift, so as the runner passes the bright facets change - the cut stone's sparkle.
        void GemLate()
        {
            var eye = Camera.main;
            foreach (var (mat, stone, phase) in gemFacets)
            {
                if (mat == null || stone == null) continue;
                float bearing = 0f;
                if (eye != null)
                {
                    var d = stone.InverseTransformDirection((eye.transform.position - stone.position).normalized);
                    bearing = Mathf.Atan2(d.x, d.z) + d.y * 1.3f;
                }
                if (brilliant.Contains(mat))
                {
                    // the brilliant: its lower half of BrilliantTexture or its upper (the same cut, other facets lit),
                    // flipping with the bearing every ~25 degrees - its kites trade light as you pass
                    int face = Mathf.FloorToInt(bearing / .45f + phase) & 1;
                    mat.SetVector("_BaseMap_ST", new Vector4(1f, .5f, 0f, face * .5f));
                    continue;
                }
                float shift = bearing / 1.2f * (8f / FacetBins) + Time.time * .02f + phase;
                mat.SetVector("_BaseMap_ST", new Vector4(1f, 1f, shift, 0f));
            }
        }

        void Lamps()
        {
            // R990: the door's only - the other lamps are Muted (Vents.cs Q1)
            var names = new List<string>();
            for (int i = 1; i <= 3; i++) names.Add("Cue door lamp " + i);
            foreach (var name in names)
            {
                var t = Find(name);
                if (t == null || !t.TryGetComponent<VaultCue>(out var cue)) continue;
                var go = new GameObject("Lamp light: " + name);
                go.transform.SetParent(t, false);
                var r = t.GetComponentInChildren<Renderer>(true);
                if (r != null) go.transform.position = r.transform.position;   // its bounds are not to be trusted while it is off
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.range = 2.5f;
                l.intensity = 0f;
                l.bounceIntensity = 0f;
                l.enabled = false;
                lampLights.Add(new LampLight { cue = cue, light = l, shown = r });
            }
        }

        void LandingLate()
        {
            var eye = Camera.main;
            float now = Time.time;
            foreach (var land in landings)
            {
                if (land.orbit == null) continue;
                if (land.pool != null) land.pool.localScale = Vector3.one * land.radius * 2.1f * (1f + .06f * Mathf.Sin(now * 1.4f + land.phase));
                foreach (var s in land.stars)
                {
                    if (s.t == null) continue;
                    if (now < s.start)
                    {
                        if (s.t.localScale != Vector3.zero) s.t.localScale = Vector3.zero;
                        continue;
                    }
                    if (s.length <= 0f)
                    {
                        // a new pop somewhere on the face
                        var p = Random.insideUnitCircle * land.radius * .8f;
                        s.t.localPosition = new Vector3(p.x, .07f, p.y);
                        s.length = Random.Range(.45f, .75f);
                        s.size = Random.Range(.16f, .28f);
                        s.turn = Random.value < .5f ? -90f : 90f;
                    }
                    float u = (now - s.start) / s.length;
                    if (u >= 1f)
                    {
                        s.start = now + Random.Range(.25f, 1.4f);
                        s.length = 0f;
                        s.t.localScale = Vector3.zero;
                        continue;
                    }
                    float k = Mathf.Sin(u * Mathf.PI);
                    s.t.localScale = Vector3.one * s.size * k * k;
                    if (eye != null) s.t.rotation = Quaternion.LookRotation(s.t.position - eye.transform.position) * Quaternion.Euler(0f, 0f, s.turn * u);
                }
            }
            // L7: up to eight glints a second over the hall's still gold
            if (glintSpots.Count > 0)
            {
                glintClock += Time.deltaTime * 8f;
                while (glintClock >= 1f)
                {
                    glintClock -= 1f;
                    Glint(glintSpots[Random.Range(0, glintSpots.Count)], .18f, .3f, GlintWhite);
                }
            }
            GemLate();
            // L8: a facet catching the light now and then, on each gem
            if (gemStones.Count > 0 && Time.time >= gemGlintAt)
            {
                gemGlintAt = Time.time + Random.Range(.12f, .25f);
                var r = gemStones[Random.Range(0, gemStones.Count)];
                if (r != null && r.enabled)
                {
                    var b = r.bounds;
                    var p = b.center + Vector3.Scale(Random.insideUnitSphere, b.extents * .8f);
                    Glint(p, .2f, .2f, Color.white);
                }
            }
            // L9: the big lamps' lights follow their lamps
            foreach (var ll in lampLights)
            {
                if (ll.light == null || ll.cue == null) continue;
                bool shown = ll.cue.Shown && (ll.shown == null || ll.shown.enabled);
                var state = ll.cue.State;
                bool on = shown && state != R.Cue.Off;
                ll.light.enabled = on;
                if (!on) continue;
                ll.light.color = state == R.Cue.Go ? new Color(.302f, 1f, .431f) : new Color(1f, .227f, .18f);
                ll.light.intensity = 1.5f;
            }
        }
    }
}
