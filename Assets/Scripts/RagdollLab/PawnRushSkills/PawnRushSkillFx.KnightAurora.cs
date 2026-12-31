using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1253, the knight's rage (221) in the user's own words of 2026-12-30: "이 스킬 눌렀을 때 푸른 오로라 같은 게 생겼으면
    /// 좋겠어. 화면 이펙트도 생기고" - a blue aurora round its body that streams behind it as it runs, breaking out with a flare,
    /// and the same light along the edges of its own player's screen; and "지침 상태일 때 헥헥거리는 배경 없는 말풍선이랑 애 표정도
    /// 좀 지쳐 보여야 되고" - the breath in letters with nothing behind them, and a tired face: lids half down, the brows the
    /// other way round, ears hanging, its tongue out. The light is Sword Fight's northern lights (the Skill Aurora shader,
    /// PawnRushSkillFx.SwordAurora.cs) in blue. Drawn only.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        static readonly Color KrAuroraMid = Kit.Hex("#5AB8FF");
        /// <summary>What turns the shader's green, rose and violet into azure and deep blue.</summary>
        static readonly Color KrAuroraTint = new Color(0.34f, 0.92f, 2.5f);
        /// <summary>The dusk under the light, without which it is lost before a bright wall or the sky.</summary>
        static readonly Color KrAuroraDusk = new Color(0.02f, 0.13f, 0.5f);

        Material krAuroraMat, krDuskMat;

        Material KrDuskMaterial()
        {
            if (krDuskMat != null) return krDuskMat;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;
            krDuskMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Knight aurora dusk", renderQueue = 3040 };
            return krDuskMat;
        }

        Material KrAuroraMaterial()
        {
            if (krAuroraMat != null) return krAuroraMat;
            var shader = Resources.Load<Shader>("PawnRushSkillFx/SkillAurora") ?? Shader.Find("ChessFight/Skill Aurora");
            if (shader == null) return null;
            krAuroraMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Knight aurora" };
            krAuroraMat.renderQueue = 3050;   // (over the other effects, not under them as a sky)
            return krAuroraMat;
        }

        /// <summary>Ribbons of that light whose points are set anew every frame.</summary>
        sealed class KrLights
        {
            readonly GameObject go;
            readonly Mesh mesh;
            readonly MeshRenderer r;
            readonly MaterialPropertyBlock b = new MaterialPropertyBlock();
            public readonly List<Vector3> at = new List<Vector3>(), across = new List<Vector3>();
            public readonly List<Vector4> uv = new List<Vector4>();
            public readonly List<Color> tone = new List<Color>();
            readonly List<int> tris = new List<int>();
            readonly List<Color> under = new List<Color>();
            readonly KrLights dusk;
            int shaped;
            /// <summary>Its points stand in this one's space and go with it (the camera, which moves after the effects have been
            /// drawn up); null: points in the world.</summary>
            public Transform hold;

            public KrLights(Transform parent, Material m, string name, Material duskMat = null)
            {
                if (duskMat != null) dusk = new KrLights(parent, duskMat, name + " dusk");
                go = new GameObject(name);
                go.transform.SetParent(parent, false);
                mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.enabled = false;
            }

            public void Clear()
            {
                at.Clear();
                across.Clear();
                uv.Clear();
                tone.Clear();
            }

            public void Add(Vector3 p, Vector3 n, Vector4 t, float bright, float end)
            {
                at.Add(p);
                across.Add(n);
                uv.Add(t);
                tone.Add(new Color(bright, 1f, 1f, end));
            }

            /// <summary>Points in the world, <paramref name="rows"/> from foot to top for each step along a ribbon of
            /// <paramref name="steps"/> steps; as many ribbons as there are points for.</summary>
            /// <param name="shade">how dark the dusk under it is (0: none)</param>
            /// <param name="eye">where it is seen from: the dusk of a curtain is gone where it turns its edge to the eye (else a
            /// glass tube); null: a sheet before the lens, darkest at its foot</param>
            public void Show(int steps, int rows, Color light, float reveal, float flare, float since, float fold, float shade, Vector3? eye)
            {
                if (dusk != null)
                {
                    under.Clear();
                    for (int i = 0; i < at.Count; i++)
                    {
                        float h = uv[i].y, soft = (1f - h) * (1f - h);
                        if (eye.HasValue)
                        {
                            Vector3 way = eye.Value - at[i];
                            way.y = 0f;
                            float face = Mathf.Abs(Vector3.Dot(way.normalized, across[i]));
                            soft *= Mathf.Clamp01(h * 7f + 0.25f) * face * face * (3f - 2f * face);
                        }
                        under.Add(new Color(KrAuroraDusk.r, KrAuroraDusk.g, KrAuroraDusk.b, Mathf.Clamp01(shade * soft * tone[i].a * Mathf.Min(1f, reveal))));
                    }
                    dusk.Copy(this, under);
                    dusk.hold = hold;
                    dusk.Shape(steps, rows);
                }
                Shape(steps, rows);
                b.SetColor("_Color", light);
                b.SetFloat("_Reveal", reveal);
                b.SetFloat("_Flare", flare);
                b.SetFloat("_Since", since);
                b.SetFloat("_Fold", fold);
                r.SetPropertyBlock(b);
            }

            void Copy(KrLights from, List<Color> colours)
            {
                Clear();
                at.AddRange(from.at);
                across.AddRange(from.across);
                uv.AddRange(from.uv);
                tone.AddRange(colours);
            }

            void Shape(int steps, int rows)
            {
                if (hold != null)
                {
                    if (go.transform.parent != hold) go.transform.SetParent(hold, false);
                    go.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                }
                else go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.transform.localScale = Vector3.one;
                if (shaped != at.Count)
                {
                    tris.Clear();
                    int one = steps * rows;
                    for (int c = 0; c + one <= at.Count; c += one)
                        for (int i = 0; i < steps - 1; i++)
                            for (int k = 0; k < rows - 1; k++)
                            {
                                int a = c + i * rows + k;
                                tris.Add(a); tris.Add(a + 1); tris.Add(a + rows);
                                tris.Add(a + 1); tris.Add(a + rows + 1); tris.Add(a + rows);
                            }
                    mesh.Clear();
                }
                mesh.SetVertices(at);
                mesh.SetNormals(across);
                mesh.SetUVs(0, uv);
                mesh.SetColors(tone);
                if (shaped != at.Count) mesh.SetTriangles(tris, 0);
                shaped = at.Count;
                mesh.RecalculateBounds();
                r.enabled = true;
            }

            public void Destroy()
            {
                dusk?.Destroy();
                if (go != null) Object.Destroy(go);
                if (mesh != null) Object.Destroy(mesh);
            }
        }

        // ---------------------------------------------------------------- round the body

        /// <summary>The curtains: where each starts and how far round the body it goes (degrees), how far out (m), how high (m),
        /// its seed, its brightness.</summary>
        static readonly float[,] KrCurtains =
        {
            {   0f, 200f, 0.50f, 1.75f, 0.21f, 1f    },
            {  70f, 180f, 0.68f, 2.10f, 0.58f, 0.9f  },
            { 140f, 200f, 0.56f, 1.60f, 0.87f, 1f    },
            { 210f, 180f, 0.62f, 1.90f, 0.42f, 0.9f  },
            { 280f, 200f, 0.53f, 1.70f, 0.71f, 1f    },
            { 340f, 180f, 0.65f, 2.00f, 0.13f, 0.9f  },
        };

        /// <summary>The aurora round the knight as long as it dances: curtains turning slowly round it from the floor up,
        /// their tops drawn after it when it moves; a glow on the floor. It breaks out with a flare and sinks away at the end.</summary>
        void KrAurora(RagdollPawn by, KrShow show)
        {
            if (show.lit || by == null) return;
            var mat = KrAuroraMaterial();
            if (mat == null) return;
            show.lit = true;
            const int steps = 26, rows = 6, kept = 40;
            var lights = new KrLights(root, mat, "Knight aurora", KrDuskMaterial());
            var glow = LightStrip(KrAuroraMid);
            var ringPts = new List<Vector3>(42);
            var was = new List<Vector3>(kept);
            float born = Clock, level = 0f, turn = Random.Range(0f, 360f), kept01 = 0f, veil = 1f;
            var f = kit.Run(130f, (fx, d) =>
            {
                bool on = by != null && by.RageSeen;
                if (by == null || (!on && level <= 0.01f)) return false;
                float age = Clock - born;
                level = Mathf.MoveTowards(level, on ? 1f : 0f, d * (on ? 4f : 2.2f));
                // (Thin round it once it has broken out, and next to nothing in its steps: what counts then is what the body does.)
                veil = Mathf.MoveTowards(veil, by.KdSteps ? 0.12f : age < 0.6f ? 1f : 0.42f, d * 5f);
                turn += d * 34f;
                // Where its feet were, forty steps of 1/60 s back.
                Vector3 feet = by.FeetPoint;
                if (was.Count == 0) for (int i = 0; i < kept; i++) was.Add(feet);
                kept01 += d;
                while (kept01 >= 1f / 60f)
                {
                    kept01 -= 1f / 60f;
                    was.Insert(0, feet);
                    if (was.Count > kept) was.RemoveAt(kept);
                }
                bool last = on && by.RageLeft <= KnightRushFeel.LastSeconds;
                float flicker = last ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(age * 9f)) : 1f, pulse = 1f + 0.5f * Mathf.Clamp01(1f - (Clock - show.popped) / 0.35f);
                lights.Clear();
                for (int c = 0; c < KrCurtains.GetLength(0); c++)
                {
                    float start = KrCurtains[c, 0] + turn * (c == 1 ? -0.7f : 1f), span = KrCurtains[c, 1], r0 = KrCurtains[c, 2], high = KrCurtains[c, 3], seed = KrCurtains[c, 4];
                    for (int i = 0; i < steps; i++)
                    {
                        float u = i / (steps - 1f), a = (start + span * u) * Mathf.Deg2Rad, end = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) * 3.6f);
                        Vector3 out4 = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        float wide = r0 * (1f + 0.14f * Mathf.Sin(a * 3f + age * 2.1f + seed * 9f));
                        for (int k = 0; k < rows; k++)
                        {
                            float h = k / (rows - 1f);
                            // (the higher the later it follows: the tops stream behind)
                            Vector3 c0 = was[Mathf.Min(was.Count - 1, Mathf.RoundToInt(h * h * (kept - 1) * 0.62f))];
                            float lean = wide * (1f + 0.35f * h * h);
                            lights.Add(c0 + out4 * lean + Vector3.up * (0.03f + high * h * (0.7f + 0.3f * end)), out4, new Vector4(span * u * 0.5f + c * 60f, h, seed, 7f), KrCurtains[c, 5] * pulse, end);
                        }
                    }
                }
                float reveal = Mathf.Clamp01(age / 0.45f) * 1.3f, flare = 3.2f * Mathf.Exp(-Mathf.Max(0f, age - 0.1f) / 0.35f) + 1.6f * (pulse - 1f);
                var cam = ViewCamera;
                lights.Show(steps, rows, KrAuroraTint * (1.3f * level * flicker * veil), reveal, flare, age, 0.03f, 0.3f * level * flicker * veil, cam != null ? cam.transform.position : feet + Vector3.back * 4f);
                // The light it throws on the floor.
                Vector3 floor = RealGround(feet + Vector3.up * 0.3f) + Vector3.up * 0.04f;
                ringPts.Clear();
                for (int i = 0; i <= 40; i++)
                {
                    float a = i * Mathf.PI * 2f / 40f;
                    ringPts.Add(floor + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.6f);
                }
                glow.Build(ringPts, i => 0.34f, kit.Eye, true);
                glow.opacity = (by.Grounded ? 0.2f : 0.06f) * level * flicker * pulse;
                glow.Apply();
                return true;
            });
            f.strips.Add(glow);
            f.end = () =>
            {
                show.lit = false;
                lights.Destroy();
            };
        }

        // ---------------------------------------------------------------- along the screen

        /// <summary>The same light on the screen of the one who dances: hanging in from its edges, strong as it breaks
        /// out and each time it wins time, then only a border, trembling at the last.</summary>
        void KrScreenAurora(RagdollPawn by, KrShow show)
        {
            if (by == null || by != Viewer) return;
            var mat = KrAuroraMaterial();
            if (mat == null) return;
            const int steps = 90, rows = 4, sheets = 3;
            var lights = new KrLights(root, mat, "Knight aurora on the screen", KrDuskMaterial());
            float born = Clock, level = 0f;
            var f = kit.Run(130f, (fx, d) =>
            {
                bool on = by != null && by.RageSeen && by == Viewer;
                var cam = ViewCamera;
                if (by == null || cam == null || (!on && level <= 0.01f)) return false;
                float age = Clock - born;
                level = Mathf.MoveTowards(level, on ? 1f : 0f, d * (on ? 5f : 2f));
                bool last = on && by.RageLeft <= KnightRushFeel.LastSeconds;
                float burst = Mathf.Exp(-age / 0.55f), pulse = Mathf.Clamp01(1f - (Clock - show.popped) / 0.4f);
                float deep = 0.115f + 0.25f * burst + 0.05f * pulse, bright = (last ? 0.4f + 0.45f * Mathf.Abs(Mathf.Sin(age * 8f)) : 0.55f) + 1f * burst + 0.4f * pulse;
                // A sheet right before the lens, as large as the picture there.
                float z = cam.nearClipPlane + 0.12f, hh = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * z, hw = hh * cam.aspect;
                lights.hold = cam.transform;
                lights.Clear();
                // (three sheets of it: each is lit only in stretches, together they leave no side of the frame dark)
                for (int c = 0; c < sheets; c++)
                    for (int i = 0; i < steps; i++)
                    {
                        // Once round the frame from the middle of its foot, the second half the first one's mirror (no seam);
                        // inward toward the middle.
                        float u = i / (steps - 1f), a = u * Mathf.PI * 2f - Mathf.PI * 0.5f, half = Mathf.Min(u, 1f - u);
                        float cx = Mathf.Cos(a), cy = Mathf.Sin(a), m = Mathf.Max(Mathf.Abs(cx), Mathf.Abs(cy));
                        Vector2 edge = new Vector2(cx / m, cy / m) * 1.03f;
                        float reach = deep * (edge.y > 0.6f ? 1.25f : edge.y < -0.6f ? 0.6f : 1f) * (0.75f + 0.45f * Mathf.PerlinNoise(half * 18f + c * 7.3f, age * 0.5f));
                        for (int k = 0; k < rows; k++)
                        {
                            float h = k / (rows - 1f);
                            Vector2 p = Vector2.Lerp(edge, new Vector2(edge.x * (1f - reach * 1.6f), edge.y * (1f - reach * 2.2f)), h);
                            lights.Add(new Vector3(p.x * hw, p.y * hh, z), Vector3.back, new Vector4(half * 300f + c * 55f, h, 0.37f + 0.29f * c, 7f), 1f, 1f);
                        }
                    }
                lights.Show(steps, rows, KrAuroraTint * (bright * level), Mathf.Clamp01(age / 0.3f) * 1.3f, 1.2f * burst + pulse, age, 0f, (0.26f + 0.24f * burst) * level, null);
                return true;
            });
            f.end = lights.Destroy;
        }

        // ---------------------------------------------------------------- the breath in letters

        /// <summary>"헥": the letter alone, popping up by its head on a breath and drifting off, leaning now one way, now the
        /// other.</summary>
        /// <param name="way">from the body to the head: that way they go, off the body</param>
        void KrBreathWord(RagdollPawn by, Vector3 head, Vector3 way, int n, float big)
        {
            if (font == null || kit == null || NoGui) return;
            var text = new Text3D(root, font, Loc.T("헥"), Color.white, 0.2f * big, true);
            var cam0 = ViewCamera;
            // (off to a side of the head as the camera sees it, so that two breaths read as one word)
            Vector3 side = cam0 != null ? cam0.transform.right : Vector3.Cross(Vector3.up, way);
            way = way.sqrMagnitude > 0.01f ? way.normalized : side;
            float hand = Vector3.Dot(way, side) >= 0f ? 1f : -1f, roll = (n % 2 == 0 ? 11f : -9f) * hand;
            Vector3 at = head + side * (hand * (n % 2 == 0 ? 0.1f : 0.34f)) + Vector3.up * (n % 2 == 0 ? 0.3f : 0.38f);
            const float life = 0.86f;
            var f = kit.Run(life, (fx, d) =>
            {
                var cam = ViewCamera;
                float t = fx.age / life, pop = Kit.EaseOutBack(Mathf.Clamp01(fx.age / 0.13f)), gone = Mathf.Clamp01((t - 0.62f) / 0.38f);
                at += (way * 0.2f + Vector3.up * 0.26f) * (d * (1f - 0.6f * t));
                text.Place(at, cam, Mathf.Max(0.01f, pop * (1f + 0.12f * t)), 1f - gone * gone);
                if (cam != null) text.root.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, roll + 3f * Mathf.Sin(fx.age * 12f));
                return true;
            });
            f.end = text.Destroy;
        }

        // ---------------------------------------------------------------- the tired face

        static readonly Dictionary<Mesh, Mesh> krTired = new Dictionary<Mesh, Mesh>();

        /// <summary>Puts the tired face on (or takes it off again): the same body, its eyes, brows and ears another way.</summary>
        void KrFace(RagdollPawn by, KrShow show, bool tired)
        {
            var skin = by != null ? by.skin as SkinnedMeshRenderer : null;
            if (skin == null) return;
            if (!tired)
            {
                if (show.faceWas != null && skin.sharedMesh == show.faceOn) skin.sharedMesh = show.faceWas;
                show.faceWas = show.faceOn = null;
                return;
            }
            if (show.faceWas != null) return;
            var was = skin.sharedMesh;
            var on = KrTiredMesh(was, skin.bones);
            if (on == null) return;
            show.faceWas = was;
            show.faceOn = on;
            skin.sharedMesh = on;
        }

        /// <summary>That mesh with a tired face (made once): of the knight's head its separate parts are known by where they
        /// are - the ears highest, the cheek lowest, the glint smallest, of the two left the brow over the eye. Null when the
        /// head is not built so.</summary>
        static Mesh KrTiredMesh(Mesh from, Transform[] bones)
        {
            if (from == null || !from.isReadable) return null;
            if (krTired.TryGetValue(from, out var made)) return made;
            krTired[from] = null;
            int headBone = System.Array.FindIndex(bones, b => b != null && b.name.EndsWith("Head", System.StringComparison.Ordinal));
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            from.GetVertices(v);
            from.GetNormals(n);
            from.GetUVs(0, uv);
            var weights = new List<BoneWeight>(from.boneWeights);
            var tris = new List<int>(from.triangles);
            if (headBone < 0 || n.Count != v.Count || uv.Count != v.Count || weights.Count != v.Count || from.subMeshCount != 1) return null;

            // Its parts: what hangs together by corners at the same place.
            float fine = 20000f / Mathf.Max(1e-6f, from.bounds.size.magnitude);
            var at = new Dictionary<Vector3Int, int>(v.Count);
            var up = new int[v.Count];
            for (int i = 0; i < v.Count; i++)
            {
                var key = Vector3Int.RoundToInt(v[i] * fine);
                if (!at.TryGetValue(key, out int same)) at[key] = same = i;
                up[i] = same;
            }
            int Top(int i)
            {
                while (up[i] != i) i = up[i] = up[up[i]];
                return i;
            }
            for (int i = 0; i < tris.Count; i += 3)
            {
                int a = Top(tris[i]);
                up[Top(tris[i + 1])] = a;
                up[Top(tris[i + 2])] = a;
            }
            var parts = new Dictionary<int, List<int>>();
            for (int i = 0; i < v.Count; i++)
            {
                int t = Top(i);
                if (!parts.TryGetValue(t, out var list)) parts[t] = list = new List<int>();
                list.Add(i);
            }
            var left = new List<List<int>>();
            var right = new List<List<int>>();
            foreach (var list in parts.Values)
            {
                Vector3 c = Middle(v, list);
                if (weights[list[0]].boneIndex0 != headBone || Mathf.Abs(c.x) < 0.02f * from.bounds.size.z) continue;
                (c.x > 0f ? right : left).Add(list);
            }
            if (left.Count != 5 || right.Count != 5) return null;
            float unit = 0f;
            int eyeUv = -1, cheekUv = -1;
            foreach (var side in new[] { left, right })
            {
                side.Sort((a, b) => Middle(v, b).z.CompareTo(Middle(v, a).z));
                var ear = side[0];
                side.RemoveAt(0);
                side.Sort((a, b) => Spread(v, a).CompareTo(Spread(v, b)));
                var glint = side[0];
                side.RemoveAt(0);
                side.Sort((a, b) => Middle(v, b).z.CompareTo(Middle(v, a).z));
                List<int> brow = side[0], eye = side[1], cheek = side[2];
                Vector3 c = Middle(v, eye);
                float sign = Mathf.Sign(c.x);
                // The eye's own plane: outward is where it is thinnest.
                Vector3 outward = Vector3.right * sign;
                float thin = float.MaxValue;
                for (int deg = -80; deg <= 80; deg += 4)
                {
                    Vector3 way = Quaternion.AngleAxis(deg, Vector3.forward) * (Vector3.right * sign);
                    float sum = 0f;
                    for (int i = 0; i < eye.Count; i += 5)
                    {
                        float s = Vector3.Dot(v[eye[i]] - c, way);
                        sum += s * s;
                    }
                    if (sum >= thin) continue;
                    thin = sum;
                    outward = way;
                }
                Vector3 high = Vector3.forward, ahead = Vector3.Cross(high, outward).normalized;
                if (ahead.y > 0f) ahead = -ahead;   // (the model looks along -y, up is z)
                float tall = 0f, wide = 0f;
                foreach (int i in eye)
                {
                    tall = Mathf.Max(tall, Mathf.Abs(Vector3.Dot(v[i] - c, high)));
                    wide = Mathf.Max(wide, Mathf.Abs(Vector3.Dot(v[i] - c, ahead)));
                }
                unit = tall / 0.051f;   // (a metre, in this mesh)
                eyeUv = eye[0];
                cheekUv = cheek[0];
                // The lid: the upper half drawn down onto a line that hangs toward the back.
                float Lid(Vector3 p) => tall * (0.02f + 0.3f * Mathf.Clamp(Vector3.Dot(p - c, ahead) / wide, -1f, 1f));
                foreach (int i in eye)
                {
                    float h = Vector3.Dot(v[i] - c, high), lid = Lid(v[i]);
                    if (h > lid) v[i] += high * ((h - lid) * -0.94f);
                }
                Vector3 g = Middle(v, glint), to = c + high * (-0.42f * tall) + ahead * (0.25f * wide);
                Vector3 move = to - g;
                move -= outward * Vector3.Dot(move, outward);
                foreach (int i in glint) v[i] = g + (v[i] - g) * 0.62f + move;
                // The brow: as steep as it scowled, now the other way: up in front, down behind.
                Vector3 b = Middle(v, brow);
                float ah = 0f, aa = 0f;
                foreach (int i in brow)
                {
                    float a = Vector3.Dot(v[i] - b, ahead);
                    ah += a * Vector3.Dot(v[i] - b, high);
                    aa += a * a;
                }
                float turn = 24f - Mathf.Atan2(ah, aa) * Mathf.Rad2Deg;
                float cos = Mathf.Cos(turn * Mathf.Deg2Rad), sin = Mathf.Sin(turn * Mathf.Deg2Rad);
                Vector3 Turned(Vector3 p)
                {
                    float a = Vector3.Dot(p, ahead), h = Vector3.Dot(p, high);
                    return p + ahead * (a * cos - h * sin - a) + high * (a * sin + h * cos - h);
                }
                foreach (int i in brow)
                {
                    v[i] = b + Turned(v[i] - b) + high * (0.012f * unit);
                    n[i] = Turned(n[i]);
                }
                // The cheeks flushed; the ears hanging out to the sides.
                Vector3 ch = Middle(v, cheek);
                foreach (int i in cheek) v[i] = ch + (v[i] - ch) * 1.35f;
                Vector3 e = Middle(v, ear), root = new Vector3(e.x * 0.72f, e.y, e.z - 0.082f * unit);
                Quaternion hang = Quaternion.AngleAxis(82f * sign, Vector3.up) * Quaternion.AngleAxis(-14f, Vector3.right);
                foreach (int i in ear)
                {
                    v[i] = root + hang * (v[i] - root);
                    n[i] = hang * n[i];
                }
            }
            // The mouth open under its nose, the tongue out of it to one side.
            void Round(Vector3 c, Vector3 half, int uvOf, System.Func<Vector3, Vector3> bend)
            {
                const int around = 12, along = 8;
                int first = v.Count;
                for (int i = 0; i <= along; i++)
                    for (int k = 0; k <= around; k++)
                    {
                        float a = Mathf.PI * i / along, q = 2f * Mathf.PI * k / around;
                        Vector3 d = new Vector3(Mathf.Sin(a) * Mathf.Cos(q), Mathf.Sin(a) * Mathf.Sin(q), Mathf.Cos(a));
                        v.Add(c + bend(Vector3.Scale(d, half)) * unit);
                        n.Add(new Vector3(d.x / half.x, d.y / half.y, d.z / half.z).normalized);
                        uv.Add(uv[uvOf]);
                        weights.Add(new BoneWeight { boneIndex0 = headBone, weight0 = 1f });
                    }
                for (int i = 0; i < along; i++)
                    for (int k = 0; k < around; k++)
                    {
                        int a = first + i * (around + 1) + k, r = a + around + 1;
                        tris.Add(a); tris.Add(r); tris.Add(a + 1);
                        tris.Add(a + 1); tris.Add(r); tris.Add(r + 1);
                    }
            }
            Vector3 mouth = new Vector3(0f, -0.302f, 0.622f) * unit;
            Round(mouth, new Vector3(0.036f, 0.02f, 0.017f), eyeUv, p => p);
            Round(mouth + new Vector3(0.014f, -0.012f, -0.046f) * unit, new Vector3(0.024f, 0.009f, 0.056f), cheekUv, p => p + new Vector3(0.1f * -p.z, -4.5f * p.z * p.z, 0f));

            var m = new Mesh { name = from.name + " (tired)", hideFlags = HideFlags.HideAndDontSave };
            m.indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.boneWeights = weights.ToArray();
            m.bindposes = from.bindposes;
            m.SetTriangles(tris, 0);
            m.bounds = from.bounds;
            if (from.tangents.Length > 0) m.RecalculateTangents();
            krTired[from] = m;
            return m;
        }

        static Vector3 Middle(List<Vector3> v, List<int> of)
        {
            Vector3 lo = v[of[0]], hi = lo;
            foreach (int i in of)
            {
                lo = Vector3.Min(lo, v[i]);
                hi = Vector3.Max(hi, v[i]);
            }
            return (lo + hi) * 0.5f;
        }

        static float Spread(List<Vector3> v, List<int> of)
        {
            Vector3 lo = v[of[0]], hi = lo;
            foreach (int i in of)
            {
                lo = Vector3.Min(lo, v[i]);
                hi = Vector3.Max(hi, v[i]);
            }
            return (hi - lo).sqrMagnitude;
        }
    }
}
