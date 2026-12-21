using System;
using System.Collections.Generic;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // The tigers' hill dressed (R1121, 2026-12-21; the user on the Play: "호랑이 언덕 옆에 블록 아웃이 여전히 보임 호랑이
    // 언덕이 텍스쳐가 허전해 보임", then "호랑이 언덕은 입자로 해서 약간의 현실감을 높여"):
    //   - the builder's slate fills under the hill ("RM tigers' hill (fill)" and its tops, "RM tigers' bank (fill)") stop
    //     drawing: their slice boxes poked out past the hill's ends and outer edge (colliders kept);
    //   - the hill's grass mesh wears RM_HillGrass (rm_hill_grass.py: mown light and dark patches, little flowers);
    //   - a stone retaining wall with a marble coping closes the hill's south end over the komodo pen (bearing 214) and its
    //     outer edge along the bars - the tiers' walls, where the grass skirt used to show;
    //   - grass tufts stand on the hill (blades in 4-degree chunks that drop out far off), off the meat lines' grooves;
    //   - and particles: each running tiger kicks up a little earth dust and grass bits, and a few petals and grass seeds
    //     drift over the hill on the wind - kept few (the kitchen's "먼지는 … 약간만").
    // All pictures: no colliders, nothing sent online; the kicks follow the tigers the shared clock already moves.
    public sealed partial class RoyalMenagerieDressing
    {
        public static bool HillOn = true;
        public const float HillB0 = 214f, HillB1 = 310f, TuftsPerSquareMetre = 4f, TuftChunk = 4f, TuftCut = .05f;
        public int HillFillsHidden, HillTufts, HillTuftChunks, HillKickers;
        public GameObject HillWalls;
        public Material HillLawn;

        static readonly Action<RoyalMenagerieDressing> TigersHill = d => { if (HillOn) d.DressHill(); };

        void DressHill()
        {
            var frame = transform.Find(RoyalMenagerieBuilder.FrameName);
            if (frame == null) return;
            foreach (var n in new[] { "RM tigers' hill (fill)", "RM tigers' hill (fill) top", "RM tigers' bank (fill)" })
                HillFillsHidden += Cover(frame, n, Covered);

            HillLawn = Resources.Load<Material>(MaterialFolder + "RM_HillGrass");
            Renderer hill = null;
            foreach (var t in FindAll("RM tigers' hill"))
                if (t.TryGetComponent<MeshRenderer>(out var mr))
                {
                    if (HillLawn != null) mr.sharedMaterial = HillLawn;
                    hill = mr;
                }

            HillWalls = Walls(frame);
            // the blades grow over the whole hill instead of the tufts (12-21, "언덕 전체로 넓히기"); the tufts only where a
            // machine cannot draw the blades
            if (!BladesOn || !SowBlades(frame)) Tufts(frame);
            var kicks = new GameObject("RM tigers' hill's air (model)");
            kicks.transform.SetParent(frame, false);
            var air = kicks.AddComponent<HillAir>();
            air.Configure(hill, GetComponentsInChildren<MeatLineTiger>(true));
            HillKickers = air.Tigers;
        }

        // ------------------------------------------------------------------ the walls

        GameObject Walls(Transform frame)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var stone = new List<int>();
            var coping = new List<int>();
            void Quad(List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 e, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ue)
            {
                int k = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(e);
                uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ue);
                tris.Add(k); tris.Add(k + 1); tris.Add(k + 2); tris.Add(k); tris.Add(k + 2); tris.Add(k + 3);
            }
            // a face from a..b (the top line), down to the floor, facing `outward`; then the coping on the top line
            void Run(IList<Vector3> top, IList<Vector3> outward, IList<Vector3> inward)
            {
                float run = 0f;
                for (int i = 0; i + 1 < top.Count; i++)
                {
                    Vector3 a = top[i], b = top[i + 1];
                    float step = Vector3.Distance(new Vector3(a.x, 0f, a.z), new Vector3(b.x, 0f, b.z));
                    Vector3 fa = new Vector3(a.x, 0f, a.z), fb = new Vector3(b.x, 0f, b.z);
                    var u0 = run * .5f; var u1 = (run + step) * .5f;
                    // face the stone outward whichever way the points run
                    Vector3 n = Vector3.Cross(b - a, Vector3.down);
                    if (Vector3.Dot(n, outward[i]) >= 0f) Quad(stone, a, b, fb, fa, new Vector2(u0, a.y * .5f), new Vector2(u1, b.y * .5f), new Vector2(u1, 0f), new Vector2(u0, 0f));
                    else Quad(stone, b, a, fa, fb, new Vector2(u1, b.y * .5f), new Vector2(u0, a.y * .5f), new Vector2(u0, 0f), new Vector2(u1, 0f));
                    // the coping: a marble cap 6 cm proud of the face, 8 cm over the grass, its outer side down to 6 cm under
                    Vector3 oa = a + outward[i] * .06f, ob = b + outward[i + 1] * .06f, ia = a + inward[i] * .24f, ib = b + inward[i + 1] * .24f;
                    Vector3 up = Vector3.up * .08f, dn = Vector3.down * .07f;
                    Vector3 na = Vector3.Cross(ob - oa, Vector3.up);
                    bool flip = Vector3.Dot(na, outward[i]) < 0f;
                    if (!flip)
                    {
                        Quad(coping, ia + up, ib + up, ob + up, oa + up, new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, .15f), new Vector2(u0, .15f));
                        Quad(coping, oa + up, ob + up, ob + dn, oa + dn, new Vector2(u0, .15f), new Vector2(u1, .15f), new Vector2(u1, .22f), new Vector2(u0, .22f));
                    }
                    else
                    {
                        Quad(coping, ib + up, ia + up, oa + up, ob + up, new Vector2(u1, 0f), new Vector2(u0, 0f), new Vector2(u0, .15f), new Vector2(u1, .15f));
                        Quad(coping, ob + up, oa + up, oa + dn, ob + dn, new Vector2(u1, .15f), new Vector2(u0, .15f), new Vector2(u0, .22f), new Vector2(u1, .22f));
                    }
                    run += step;
                }
            }

            // the south end over the komodo pen: the hill's section at bearing 214, 3 cm out toward the pen
            var top = new List<Vector3>();
            var outw = new List<Vector3>();
            var inw = new List<Vector3>();
            for (float r = T.BankFoot - .2f; ; r += .25f)
            {
                float rr = Mathf.Min(r, T.TierR1 + .03f);
                float b = HillB0 - .03f / rr * Mathf.Rad2Deg;
                top.Add(T.P(b, rr, T.Ground(Mathf.Min(rr, T.TierR1), HillB0) + .02f));
                Vector3 side = (T.P(b - 1f, rr) - T.P(b, rr)).normalized;
                outw.Add(side); inw.Add(-side);
                if (rr >= T.TierR1 + .03f) break;
            }
            Run(top, outw, inw);
            // the outer edge along the bars, 3 cm outside the grass skirt
            top.Clear(); outw.Clear(); inw.Clear();
            for (float b = HillB0; ; b += .5f)
            {
                float bb = Mathf.Min(b, HillB1);
                top.Add(T.P(bb, T.TierR1 + .03f, T.Ground(T.TierR1, bb) + .02f));
                Vector3 o = (T.P(bb, 1f) - T.P(bb, 0f)).normalized;
                outw.Add(o); inw.Add(-o);
                if (bb >= HillB1) break;
            }
            Run(top, outw, inw);

            var mesh = new Mesh { name = "RM tigers' hill's walls" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(stone, 0);
            mesh.SetTriangles(coping, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var go = new GameObject("RM tigers' hill's walls (model)");
            go.transform.SetParent(frame, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { Library("RM | stone"), Library("RM | marble") };
            return go;
        }

        // ------------------------------------------------------------------ the grass tufts

        // Off the meat lines' grooves and their winches, off the hill's ends.
        static bool OnLine(float r, float b)
        {
            if (Mathf.Abs(Mathf.DeltaAngle(b, HillB0)) * Mathf.Deg2Rad * r < .35f) return true;
            if (Mathf.Abs(Mathf.DeltaAngle(b, HillB1)) * Mathf.Deg2Rad * r < .35f) return true;
            for (int k = 0; k < T.LineB.Length; k++)
            {
                if (r > T.WinchR + 1.6f) continue;
                float across = Mathf.Abs(Mathf.DeltaAngle(b, T.LineBearing(k, Mathf.Min(r, T.TigTop)))) * Mathf.Deg2Rad * r;
                if (across < .55f) return true;
                if (r > T.WinchR - 1.6f && across < 1.6f) return true;
            }
            return false;
        }

        void Tufts(Transform frame)
        {
            var rnd = new System.Random(1121);
            float R() => (float)rnd.NextDouble();
            var dark = Instantiate(Library("RM | leaf"));
            var light = Instantiate(Library("RM | leaf young") ?? Library("RM | leaf"));
            foreach (var (m, c) in new[] { (dark, new Color(.30f, .50f, .10f)), (light, new Color(.50f, .68f, .16f)) })
            {
                if (m == null) continue;
                m.name = c.g < .6f ? "RM hill tuft (dark)" : "RM hill tuft (light)";
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .08f);
                m.doubleSidedGI = true;
            }
            float r0 = T.BankFoot + .3f, r1 = T.TierR1 - .25f;
            for (float c0 = HillB0; c0 < HillB1 - .01f; c0 += TuftChunk)
            {
                float c1 = Mathf.Min(c0 + TuftChunk, HillB1);
                float area = (c1 - c0) * Mathf.Deg2Rad * .5f * (r1 * r1 - r0 * r0);
                int count = Mathf.RoundToInt(area * TuftsPerSquareMetre);
                var verts = new List<Vector3>();
                var normals = new List<Vector3>();
                var trisDark = new List<int>();
                var trisLight = new List<int>();
                int placed = 0;
                for (int i = 0; i < count; i++)
                {
                    float r = Mathf.Sqrt(Mathf.Lerp(r0 * r0, r1 * r1, R())), b = Mathf.Lerp(c0, c1, R());
                    if (OnLine(r, b)) continue;
                    var foot = T.P(b, r, T.Ground(r, b) - .02f);
                    // the ground's normal: blades shade like the lawn under them, not lit as cards
                    Vector3 nrm = Vector3.Cross(T.P(b, r + .1f, T.Ground(r + .1f, b)) - T.P(b, r - .1f, T.Ground(r - .1f, b)),
                                                T.P(b + .2f, r, T.Ground(r, b + .2f)) - T.P(b - .2f, r, T.Ground(r, b - .2f))).normalized;
                    if (nrm.y < 0f) nrm = -nrm;
                    int blades = 5 + rnd.Next(4);
                    float tall = Mathf.Lerp(.11f, .26f, R() * R());
                    var tris = R() < .4f ? trisLight : trisDark;
                    for (int j = 0; j < blades; j++)
                    {
                        float ang = R() * Mathf.PI * 2f;
                        Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                        Vector3 side = new Vector3(-dir.z, 0f, dir.x);
                        Vector3 at = foot + dir * (R() * .06f);
                        float h = tall * Mathf.Lerp(.6f, 1.1f, R()), w = Mathf.Lerp(.018f, .032f, R());
                        Vector3 tip = at + Vector3.up * h + dir * (h * Mathf.Lerp(.15f, .45f, R()));
                        int k = verts.Count;
                        verts.Add(at - side * w); verts.Add(at + side * w); verts.Add(tip);
                        normals.Add(nrm); normals.Add(nrm); normals.Add(nrm);
                        tris.Add(k); tris.Add(k + 1); tris.Add(k + 2);
                    }
                    placed++;
                }
                if (placed == 0) continue;
                var mesh = new Mesh { name = "RM hill tufts " + c0.ToString("0") };
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(verts);
                mesh.SetNormals(normals);
                mesh.subMeshCount = 2;
                mesh.SetTriangles(trisDark, 0);
                mesh.SetTriangles(trisLight, 1);
                mesh.RecalculateBounds();
                var go = new GameObject("RM hill tufts " + c0.ToString("0") + " (model)");
                go.transform.SetParent(frame, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { dark, light };
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var lod = go.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(TuftCut, new Renderer[] { mr }) });
                lod.RecalculateBounds();
                HillTufts += placed;
                HillTuftChunks++;
            }
        }

        // ------------------------------------------------------------------ the air over the hill

        // Each running tiger kicks a little earth dust and grass bits (one throw every KickEvery metres it runs, close to
        // the camera only); petals and grass seeds drift over the hill on a light wind. A picture only.
        public sealed class HillAir : MonoBehaviour
        {
            const float KickEvery = .8f, Far = 55f, Wind = .55f;
            static readonly Color Earth = new Color(.62f, .55f, .38f), Blade = new Color(.36f, .55f, .14f);
            static readonly Color[] Petals = { new Color(.98f, .97f, .92f), new Color(.98f, .72f, .84f), new Color(1f, .86f, .25f), new Color(.80f, .86f, .55f) };
            static Texture2D soft;

            readonly List<Transform> tigers = new List<Transform>();
            readonly List<Vector3> last = new List<Vector3>();
            readonly List<float> run = new List<float>();
            ParticleSystem dust, bits, drift;
            public int Tigers => tigers.Count;
            public int Thrown { get; private set; }

            public void Configure(Renderer hill, MeatLineTiger[] all)
            {
                foreach (var t in all)
                {
                    tigers.Add(t.transform);
                    last.Add(t.transform.position);
                    run.Add(0f);
                }
                dust = System("RM hill dust", 200, false);
                bits = System("RM hill grass bits", 200, false);
                var gm = bits.main;
                gm.gravityModifier = .55f;
                drift = System("RM hill petals", 60, true);
                var main = drift.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(.035f, .06f);
                var colours = new Gradient();
                colours.SetKeys(new[] { new GradientColorKey(Petals[0], 0f), new GradientColorKey(Petals[1], .35f), new GradientColorKey(Petals[2], .7f), new GradientColorKey(Petals[3], 1f) },
                                new[] { new GradientAlphaKey(.9f, 0f), new GradientAlphaKey(.9f, 1f) });
                colours.mode = GradientMode.Fixed;
                main.startColor = new ParticleSystem.MinMaxGradient(colours) { mode = ParticleSystemGradientMode.RandomColor };
                var emission = drift.emission;
                emission.enabled = true;
                emission.rateOverTime = 3.5f;
                if (hill != null)
                {
                    var shape = drift.shape;
                    shape.enabled = true;
                    shape.shapeType = ParticleSystemShapeType.MeshRenderer;
                    shape.meshRenderer = (MeshRenderer)hill;
                    shape.position = new Vector3(0f, .15f, 0f);
                }
                var vel = drift.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(Wind * .6f, Wind);
                vel.y = new ParticleSystem.MinMaxCurve(.04f, .22f);
                vel.z = new ParticleSystem.MinMaxCurve(Wind * .2f, Wind * .5f);
                var noise = drift.noise;
                noise.enabled = true;
                noise.strength = .35f;
                noise.frequency = .4f;
                var fade = drift.colorOverLifetime;
                fade.enabled = true;
                var a = new Gradient();
                a.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .15f), new GradientAlphaKey(1f, .8f), new GradientAlphaKey(0f, 1f) });
                fade.color = a;
                drift.Play();
                var df = dust.colorOverLifetime;
                df.enabled = true;
                var da = new Gradient();
                da.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                           new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.6f, .4f), new GradientAlphaKey(0f, 1f) });
                df.color = da;
                var ds = dust.sizeOverLifetime;
                ds.enabled = true;
                ds.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .6f, 1f, 1.4f));
            }

            ParticleSystem System(string name, int max, bool own)
            {
                var go = new GameObject(name);
                go.transform.SetParent(transform, false);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = true;
                main.duration = 1f;
                main.maxParticles = max;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var emission = ps.emission;
                emission.enabled = false;
                var shape = ps.shape;
                shape.enabled = false;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Billboard;
                r.sharedMaterial = Puff(name);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (!own) ps.Play();
                return ps;
            }

            static Material Puff(string name)
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) return null;
                return new Material(shader) { name = name, mainTexture = Soft() };
            }

            static Texture2D Soft()
            {
                if (soft != null) return soft;
                const int N = 32;
                var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "RM hill puff", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + .5f) / N * 2f - 1f, dy = (y + .5f) / N * 2f - 1f;
                        float al = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                        px[y * N + x] = new Color32(255, 255, 255, (byte)(al * al * 255f));
                    }
                t.SetPixels32(px);
                t.Apply(false, true);
                return soft = t;
            }

            static float Rn(float a, float b) => UnityEngine.Random.Range(a, b);

            void LateUpdate()
            {
                if (!Application.isPlaying || dust == null) return;
                var cam = Camera.main;
                var frame = transform.parent;
                for (int i = 0; i < tigers.Count; i++)
                {
                    var t = tigers[i];
                    if (t == null) continue;
                    Vector3 p = t.position, step = p - last[i];
                    last[i] = p;
                    step.y = 0f;
                    float moved = step.magnitude;
                    if (moved > 2f) { run[i] = 0f; continue; }     // a jump of the clock: nothing thrown
                    run[i] += moved;
                    if (run[i] < KickEvery) continue;
                    run[i] = 0f;
                    if (cam != null && (cam.transform.position - p).sqrMagnitude > Far * Far) continue;
                    Vector3 local = frame != null ? frame.InverseTransformPoint(p) : p;
                    float r = T.Radius(local), b = T.Bearing(local);
                    if (r < T.BankFoot - .5f || r > T.TierR1) continue;
                    Vector3 ground = T.P(b, r, T.Ground(r, b) + .05f);
                    if (frame != null) ground = frame.TransformPoint(ground);
                    Vector3 back = -step.normalized;
                    Throw(ground, back);
                }
            }

            void Throw(Vector3 at, Vector3 back)
            {
                Thrown++;
                for (int i = 0; i < 2; i++)
                    dust.Emit(new ParticleSystem.EmitParams
                    {
                        position = at + new Vector3(Rn(-.25f, .25f), Rn(0f, .08f), Rn(-.25f, .25f)),
                        velocity = back * Rn(.2f, .5f) + Vector3.up * Rn(.15f, .4f),
                        startSize = Rn(.35f, .7f),
                        startLifetime = Rn(.9f, 1.5f),
                        startColor = new Color(Earth.r * Rn(.9f, 1.05f), Earth.g * Rn(.9f, 1.05f), Earth.b, Rn(.16f, .26f)),
                        rotation = Rn(0f, 360f),
                    }, 1);
                for (int i = 0; i < 3; i++)
                    bits.Emit(new ParticleSystem.EmitParams
                    {
                        position = at + new Vector3(Rn(-.15f, .15f), Rn(0f, .05f), Rn(-.15f, .15f)),
                        velocity = back * Rn(.6f, 1.3f) + Vector3.up * Rn(.8f, 1.6f) + new Vector3(Rn(-.3f, .3f), 0f, Rn(-.3f, .3f)),
                        startSize = Rn(.04f, .07f),
                        startLifetime = Rn(.6f, .9f),
                        startColor = new Color(Blade.r * Rn(.85f, 1.15f), Blade.g * Rn(.85f, 1.15f), Blade.b, .95f),
                    }, 1);
            }
        }
    }
}
