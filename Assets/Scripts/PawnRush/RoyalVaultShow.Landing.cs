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
    //       stop drawing; in their place, riding the same thing they rode, six small white-gold stars orbiting just inside
    //       the edge (one turn in 6 s, always facing the camera) over a faint warm pool of light on the top - still "land
    //       here", without the yellow ring. (The design review: no rising dust - the steam warnings' language - and no real
    //       light on fifteen tops.)
    //   L7  rare white glints on the gold that is never walked on (hall trim, gantries, the mint's chests and bars, the
    //       forecourt's rails and lanterns), at most eight a second for the whole hall.
    //   L8  the three gem pendulums glow from inside (their own colour, HDR 1.7) and their facets catch a glint now and then
    //       (no gem lights: a red or green light sweeping the way would read as a cue).
    //   L9  a small real light on the largest signals only - the bridge coins' lamps, the door's three, the wind walls' -
    //       its colour the lamp's state (green Go, red Warn/Stop, off when the lamp is).
    public sealed partial class RoyalVaultShow
    {
        sealed class Landing { public Transform orbit; public List<Transform> stars; }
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
                var land = new Landing { orbit = orbit, stars = new List<Transform>() };
                if (poolMat != null)
                {
                    var pool = Quad("Landing pool", orbit, poolMat);
                    pool.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    pool.localScale = Vector3.one * radius * 2.1f;
                }
                if (starMat != null)
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f;
                        var star = Quad("Landing star", orbit, starMat);
                        star.localPosition = new Vector3(Mathf.Cos(a), .05f, Mathf.Sin(a)) * Mathf.Max(.3f, radius - .1f) + Vector3.up * .05f;
                        star.localScale = Vector3.one * .12f;
                        land.stars.Add(star);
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

        void Gems()
        {
            var glow = new Dictionary<string, Material>();
            var tints = new Dictionary<string, Color>
            {
                { "RV_Ruby", new Color(1f, .188f, .275f) }, { "RV_Emerald", new Color(.18f, .878f, .478f) }, { "RV_Diamond", new Color(.91f, .957f, 1f) },
            };
            for (int i = 0; i < R.GemCount; i++)
            {
                var root = Find(N.Gem(i));
                if (root == null) continue;
                foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                {
                    if (!r.enabled || r is TrailRenderer) continue;
                    var shared = r.sharedMaterials;
                    bool changed = false;
                    for (int k = 0; k < shared.Length; k++)
                    {
                        if (shared[k] == null) continue;
                        foreach (var kv in tints)
                        {
                            if (!shared[k].name.StartsWith(kv.Key)) continue;
                            if (!glow.TryGetValue(kv.Key, out var m))
                            {
                                m = new Material(shared[k]) { name = kv.Key + " (vault glow)" };
                                LitMaterials.SetEmission(m, kv.Value * 1.7f);
                                made.Add(m);
                                glow[kv.Key] = m;
                            }
                            shared[k] = m;
                            changed = true;
                        }
                    }
                    if (changed) { r.sharedMaterials = shared; gemStones.Add(r); }
                }
            }
        }

        void Lamps()
        {
            var names = new List<string>();
            for (int i = 0; i < R.BridgeCoinCount; i++) names.Add("Cue bridge coin " + (i + 1) + " lamp");
            for (int i = 1; i <= 3; i++) names.Add("Cue door lamp " + i);
            for (int i = 1; i <= 2; i++) names.Add("Cue wind " + i + " lamp");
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
            float turn = Time.deltaTime * 60f;   // one turn in 6 s
            foreach (var land in landings)
            {
                if (land.orbit == null) continue;
                land.orbit.Rotate(0f, turn, 0f, Space.Self);
                if (eye == null) continue;
                foreach (var s in land.stars)
                {
                    s.rotation = Quaternion.LookRotation(s.position - eye.transform.position);
                    float tw = 1f + .25f * Mathf.Sin(Time.time * 5f + s.GetInstanceID() * .37f);
                    s.localScale = Vector3.one * .12f * tw;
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
