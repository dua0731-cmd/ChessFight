using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 달빛 행마 (개편판, the knight's third skill) as it is seen since 2026-12-31 (the user: "나이트 달빛 행마 이펙트 업그레이드
    /// 시켜줘 스킬 색은 나이트 기존 다른 스킬 색으로 하면 되고", "온라인에서 진짜 슬로우는 아닌데 이 스킬을 쓰는 사람이랑 상대편 우리팀에도
    /// 슬로우 처럼 보이게만 해줘"):
    /// <list type="bullet">
    /// <item>he leaps three times as a knight moves: each leap a mane of light over the corner of its L, himself left behind where he
    /// took off and over the corner, half in the moon's light;</item>
    /// <item>where he went, moonlight lies on dark water, exactly as wide as the cut that is coming; the splinters his hooves threw up
    /// hang in the air;</item>
    /// <item>on every screen time seems to run slowly meanwhile: the others' pictures fall behind their bodies and are back in place
    /// before the cut (<see cref="SwordSlowLook"/>), the edges of the view dim and stretch. Nothing of the game is slowed;</item>
    /// <item>behind him a moon fills from a sickle to full: when it is full the path is cut. Light goes through it from end to end,
    /// blades of it stand up, the moon and the images he left fall in two, and everything runs again.</item>
    /// </list>
    /// The path is laid from the moves' moments (KnightMoonHop) as before, its clock is the skill's own state's; every screen has them.
    /// The look is ChessFight/Sword Moon in the amber and bronze of the knight's F and E (KnightVfxBuilder, SwordFightPawn.PieceLight),
    /// not the silver <see cref="PieceColors"/> has for him. No sounds yet. Not seen in Unity by the user yet.
    /// </summary>
    public partial class SwordFightSkillFx
    {
        static readonly int MoonPathId = Shader.PropertyToID("_Path"), MoonCountId = Shader.PropertyToID("_Count"), MoonCutId = Shader.PropertyToID("_Cut"),
            MoonTotalId = Shader.PropertyToID("_Total"), MoonPlaneId = Shader.PropertyToID("_Plane"), MoonWayId = Shader.PropertyToID("_Way"),
            MoonPowerId = Shader.PropertyToID("_Power"), MoonZTestId = Shader.PropertyToID("_ZTest"), MoonCullId = Shader.PropertyToID("_Cull");

        /// <summary>The knight's own light: the bronze of his F and E, and the amber of their hot middle.</summary>
        static readonly Color MoonBronze = new Color(0.478f, 0.243f, 0.063f).gamma, MoonAmber = new Color(1f, 0.851f, 0.659f);
        static readonly Color MoonEdge = KeepTimes(MoonBronze, 1.35f), MoonLip = KeepTimes(MoonAmber, 1.2f), MoonDeep = new Color(0.105f, 0.062f, 0.024f, 1f);

        /// <summary>How long before the cut everything is back at its own pace (s): the path is judged by where the bodies are.</summary>
        const float MoonRelease = 0.18f;
        /// <summary>How much of the night the screens get, and how far the view is drawn in (degrees).</summary>
        const float MoonNightMost = 0.85f, MoonPullMost = 3.5f;

        Material matMoonPath, matMoonSheet, matMoonGhost, matMoonDisc, matMoonRibbon, matMoonSlash, matMoonNight;
        bool moonLooked;
        SwordSlowLook slowLook;
        readonly List<MoonRun> moonRuns = new List<MoonRun>();

        /// <summary>The knight's materials, made once; false if the shader is missing.</summary>
        bool MoonReady()
        {
            if (moonLooked) return matMoonPath != null;
            moonLooked = true;
            var shader = Shader.Find("ChessFight/Sword Moon");
            if (shader == null) shader = Resources.Load<Shader>("SwordFightSkillFx/SwordMoon");
            if (shader == null || !shader.isSupported) return false;
            Material Made(string look)
            {
                var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Sword moon " + look };
                m.EnableKeyword(look);
                return m;
            }
            matMoonPath = Made("MOON_PATH");
            matMoonSheet = Made("MOON_SHEET");
            matMoonGhost = Made("MOON_GHOST");
            matMoonGhost.SetFloat(MoonCullId, (float)CullMode.Back);
            matMoonDisc = Made("MOON_DISC");
            matMoonDisc.renderQueue = 3010;   // behind the rest of it
            matMoonRibbon = Made("MOON_RIBBON");
            matMoonSlash = Made("MOON_SLASH");
            matMoonNight = Made("MOON_NIGHT");
            matMoonNight.renderQueue = 2950;   // over the scene, under every effect
            matMoonNight.SetFloat(MoonZTestId, (float)CompareFunction.Always);
            return true;
        }

        void WarmMoon(System.Action<Material, Mesh> pair)
        {
            if (!MoonReady()) return;
            foreach (var m in new[] { matMoonPath, matMoonSheet, matMoonGhost, matMoonDisc, matMoonRibbon, matMoonSlash, matMoonNight }) pair(m, kit.meshQuad);
        }

        void DestroyMoonParts()
        {
            foreach (var m in new[] { matMoonPath, matMoonSheet, matMoonGhost, matMoonDisc, matMoonRibbon, matMoonSlash, matMoonNight }) if (m != null) Destroy(m);
        }

        /// <summary>One use of it, from the first leap to the last ember.</summary>
        sealed class MoonRun
        {
            public SwordFightSkills who;
            public Vector3 way;
            /// <summary>Where it went (start, corner, landing, corner, landing ...) and how many metres along each is.</summary>
            public readonly List<Vector3> at = new List<Vector3>();
            public readonly List<float> along = new List<float>();
            /// <summary>When each leap was made (s of its clock).</summary>
            public readonly List<float> legAt = new List<float>();
            public readonly Vector4[] corners = new Vector4[8];
            /// <summary>Seconds since: the first leap; the path was cut; he was struck out of it (below 0: not yet).</summary>
            public float clock, cut = -1f, broken = -1f;
            public float water, night;
            public Kit.Fx fx;
            public bool seen;
            public KeepLight path, disc, sheet, dark;
            public Mesh sheetMesh;
            public readonly List<MoonLock> locks = new List<MoonLock>();
            public readonly List<MoonGhost> ghosts = new List<MoonGhost>();
            public readonly List<Mesh> bodies = new List<Mesh>();
            public readonly List<ShadeBit> bits = new List<ShadeBit>();

            public bool Open => cut < 0f && broken < 0f;
            public float Total => along.Count > 0 ? along[along.Count - 1] : 0f;
        }

        /// <summary>Himself as he was when he left a place: whole, then cut in two.</summary>
        sealed class MoonGhost
        {
            public KeepLight upper, lower;
            public Vector3 at, slip, normal;
            public Quaternion turn;
            public Vector3 scale;
            public float plane, along, since, most;
        }

        static float MoonEnd => SwordFightSkills.Third.knightHops * SwordFightSkills.Third.knightHopTime + SwordFightSkills.Third.knightLinger;

        void MoonShow(KeepLight l, float alpha, float clock) => l.Show(alpha, MoonEdge, MoonLip, MoonDeep, clock);

        /// <summary>The use of it that is still running, or null.</summary>
        MoonRun MoonRunOf(SwordFightSkills s)
        {
            for (int i = moonRuns.Count - 1; i >= 0; i--)
                if (moonRuns[i].who == s && moonRuns[i].Open) return moonRuns[i];
            return null;
        }

        /// <summary>Called each frame while a knight's 달빛 행마 runs, on every screen (ThirdPieceMarks): begins its picture if the
        /// state is here before the first leap's moment.</summary>
        void KnightMoonMarks(SwordFightSkills s)
        {
            if (s.Pawn == null || !MoonReady() || MoonRunOf(s) != null) return;
            if (s.ThirdStage == SfThird.Windup) StartMoon(s, Kit.FlatDir(s.ThirdDir, Vector3.forward), -SwordFightSkills.Third.knightWindup);
        }

        MoonRun StartMoon(SwordFightSkills s, Vector3 way, float clock)
        {
            var run = new MoonRun { who = s, way = way, clock = clock };
            run.path = new KeepLight(kit, matMoonPath, kit.meshQuad, "Knight moon (path)");
            run.disc = new KeepLight(kit, matMoonDisc, kit.meshQuad, "Knight moon (moon)");
            Vector4 room = new Vector4(-1e4f, -1e4f, 1e4f, 1e4f);
            var board = SwordFightEdgeFloor.Current;
            if (board != null && board.Find()) room = new Vector4(board.Area.xMin, board.Area.yMin, board.Area.xMax, board.Area.yMax);
            run.path.block.SetVector(KeepRoomId, room);
            moonRuns.Add(run);
            run.fx = kit.Run(60f, (x, d) => StepMoon(run, x, d));
            run.fx.end = () =>
            {
                moonRuns.Remove(run);
                foreach (var l in new[] { run.path, run.disc, run.sheet, run.dark }) l?.Destroy();
                foreach (var r in run.locks) r.Destroy();
                foreach (var g in run.ghosts) { g.upper.Destroy(); g.lower.Destroy(); }
                foreach (var m in run.bodies) if (m != null) Object.Destroy(m);
                if (run.sheetMesh != null) Object.Destroy(run.sheetMesh);
            };
            if (slowLook == null)
            {
                slowLook = gameObject.AddComponent<SwordSlowLook>();
                slowLook.Fx = this;
            }
            return run;
        }

        bool StepMoon(MoonRun run, Kit.Fx x, float d)
        {
            var T = SwordFightSkills.Third;
            var s = run.who;
            float hops = T.knightHops * T.knightHopTime, end = MoonEnd;
            if (run.Open)
            {
                bool on = s != null && s.Pawn != null && s.ThirdStage != SfThird.None;
                if (on)
                {
                    run.seen = true;
                    float now = s.ThirdStage == SfThird.Windup ? s.ThirdTime - T.knightWindup
                        : s.ThirdStage == SfThird.Active ? (s.ThirdDetail == SwordFightSkills.ThirdHopsText ? s.ThirdTime : hops + s.ThirdTime) : end + s.ThirdTime;
                    run.clock = Mathf.Max(run.clock, Mathf.Clamp(run.clock + d, now, now + 0.03f));
                }
                else run.clock += d;
                // (The cut's moment comes first as a rule: KnightMoonCutFx.)
                if (on && s.ThirdStage == SfThird.Recovery || run.clock > end + 0.12f || !on && run.seen && run.clock > end - 0.04f) CutMoon(run);
                else if (!on && (run.seen || run.clock > 0.3f)) run.broken = 0f;
            }
            else
            {
                run.clock += d;
                if (run.cut >= 0f) run.cut += d;
                else run.broken += d;
            }
            if (run.cut > 2.15f || run.broken > 0.34f) return false;

            float left = run.broken < 0f ? 1f : 1f - Mathf.Clamp01(run.broken / 0.3f), wait = Mathf.InverseLerp(hops, end - 0.02f, run.clock);
            // How fast what hangs in the air goes: hardly at all until the cut.
            float pace = run.Open ? Mathf.Lerp(1f, 0.10f, ShadeEase(0.03f, 0.16f, run.clock)) : 1f;
            run.water += d * (run.Open ? 0.55f : 1f);
            Vector3 eye = Eye, side = Vector3.Cross(Vector3.up, run.way);

            StepMoonPath(run, side, wait, left);
            StepMoonLeaps(run, side, eye, left, d);
            StepMoonGhosts(run, left, d);
            StepMoonBits(run, pace, d);
            StepMoonDisc(run, eye, hops, end, left, d);
            StepMoonNight(run, end, d);
            return true;
        }

        // ---------------------------------------------------------------- where he went

        void StepMoonPath(MoonRun run, Vector3 side, float wait, float left)
        {
            if (run.at.Count < 3) { MoonShow(run.path, 0f, run.water); return; }
            float front = 0f;
            for (int i = 0; i < run.legAt.Count; i++)
                front = Mathf.Lerp(run.along[i * 2], run.along[i * 2 + 2], Kit.EaseOut((run.clock - run.legAt[i]) / 0.08f));
            // One quad over the whole of it, turned along the way.
            Vector3 origin = run.at[0];
            float loA = float.MaxValue, hiA = float.MinValue, loS = float.MaxValue, hiS = float.MinValue;
            for (int i = 0; i < run.corners.Length; i++)
            {
                int k = Mathf.Min(i, run.at.Count - 1);
                Vector3 p = run.at[k];
                run.corners[i] = new Vector4(p.x, p.z, run.along[k], 0f);
                float a = Vector3.Dot(p - origin, run.way), c = Vector3.Dot(p - origin, side);
                loA = Mathf.Min(loA, a); hiA = Mathf.Max(hiA, a); loS = Mathf.Min(loS, c); hiS = Mathf.Max(hiS, c);
            }
            float half = SwordFightSkills.Third.knightHalf, past = half + 0.16f;
            Vector3 mid = origin + run.way * ((loA + hiA) * 0.5f) + side * ((loS + hiS) * 0.5f);
            ShadeLay(run.path, mid + Vector3.up * ThirdLift, run.way, (hiS - loS) * 0.5f + past, (hiA - loA) * 0.5f + past);
            run.path.block.SetVector(MoonWayId, run.way);
            run.path.block.SetVectorArray(MoonPathId, run.corners);
            run.path.block.SetFloat(MoonCountId, run.at.Count);
            run.path.block.SetFloat(MoonTotalId, run.Total);
            run.path.block.SetFloat(ThirdReachId, half);
            run.path.block.SetFloat(KeepFrontId, front);
            run.path.block.SetFloat(ThirdFillId, wait);
            run.path.block.SetFloat(MoonCutId, run.cut);
            MoonShow(run.path, left, run.water);
            if (run.sheet == null) return;
            run.sheet.block.SetFloat(MoonCutId, run.cut);
            MoonShow(run.sheet, run.cut < 0.55f ? 1f : 0f, run.water);
        }

        /// <summary>A sheet standing on the path from its start to its end (uv.x metres along, uv.y up).</summary>
        static Mesh MoonSheetMesh(MoonRun run, float high)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i + 1 < run.at.Count; i++)
            {
                float len = run.along[i + 1] - run.along[i];
                int n = Mathf.Max(1, Mathf.CeilToInt(len / 0.5f)), first = v.Count;
                for (int k = 0; k <= n; k++)
                {
                    Vector3 p = Vector3.Lerp(run.at[i], run.at[i + 1], k / (float)n) + Vector3.up * 0.01f;
                    float a = run.along[i] + len * k / n;
                    v.Add(p); v.Add(p + Vector3.up * high);
                    uv.Add(new Vector2(a, 0f)); uv.Add(new Vector2(a, 1f));
                    if (k == n) continue;
                    int q = first + k * 2;
                    t.AddRange(new[] { q, q + 1, q + 2, q + 2, q + 1, q + 3 });
                }
            }
            var m = new Mesh { name = "Knight moon (sheet)", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ---------------------------------------------------------------- his leaps, and himself where he was

        /// <summary>A lock of the mane of light: a strip along its points, turned to the eye. Seen from its end the strip's side would turn over
        /// from one point to the next, so its sides are kept the same way round and evened out along it.</summary>
        sealed class MoonLock
        {
            public const int Points = 22;
            public readonly Vector3[] p = new Vector3[Points];
            public readonly KeepLight light;
            readonly Mesh mesh;
            readonly Vector3[] v = new Vector3[Points * 2], across = new Vector3[Points];

            public MoonLock(Kit kit, Material material)
            {
                mesh = new Mesh { name = "Knight moon (lock)", hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                var uv = new Vector2[Points * 2];
                var t = new int[(Points - 1) * 6];
                for (int i = 0; i < Points; i++)
                {
                    uv[i * 2] = new Vector2(i / (Points - 1f), -1f);
                    uv[i * 2 + 1] = new Vector2(i / (Points - 1f), 1f);
                    if (i == Points - 1) break;
                    int k = i * 6, a = i * 2;
                    t[k] = a; t[k + 1] = a + 1; t[k + 2] = a + 2; t[k + 3] = a + 2; t[k + 4] = a + 1; t[k + 5] = a + 3;
                }
                mesh.vertices = v; mesh.uv = uv; mesh.triangles = t;
                light = new KeepLight(kit, material, mesh, "Knight moon (lock)");
            }

            /// <summary>Its points have moved: <paramref name="wide"/> m to either side at its middle.</summary>
            public void Lay(float wide, Vector3 eye)
            {
                if (light.t == null) return;
                light.t.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                for (int i = 0; i < Points; i++)
                {
                    // (Not made one long: where it is seen from its end it has little to say.)
                    Vector3 way = p[Mathf.Min(i + 1, Points - 1)] - p[Mathf.Max(i - 1, 0)];
                    across[i] = Vector3.Cross(way.normalized, (eye - p[i]).normalized);
                    if (i > 0 && Vector3.Dot(across[i], across[i - 1]) < 0f) across[i] = -across[i];
                }
                for (int pass = 0; pass < 4; pass++)
                {
                    Vector3 was = across[0];
                    for (int i = 1; i < Points - 1; i++)
                    {
                        Vector3 here = across[i];
                        across[i] = (was + here * 2f + across[i + 1]) * 0.25f;
                        was = here;
                    }
                }
                for (int i = 0; i < Points; i++)
                {
                    float long_ = across[i].magnitude, w = wide * (0.45f + 0.55f * Mathf.Sin(Mathf.PI * i / (Points - 1f)));
                    Vector3 side = long_ > 1e-4f ? across[i] / long_ * Mathf.Min(1f, long_ * 3f) : Vector3.zero;
                    v[i * 2] = p[i] - side * w;
                    v[i * 2 + 1] = p[i] + side * w;
                }
                mesh.vertices = v;
                mesh.RecalculateBounds();
            }

            public void Destroy()
            {
                light.Destroy();
                if (mesh != null) Object.Destroy(mesh);
            }
        }

        void StepMoonLeaps(MoonRun run, Vector3 side, Vector3 eye, float left, float d)
        {
            for (int i = 0; i < run.locks.Count; i++)
            {
                var r = run.locks[i];
                Vector3 a = run.at[i * 2] + Vector3.up * 0.75f, b = run.at[i * 2 + 1] + Vector3.up * 2.05f, c = run.at[i * 2 + 2] + Vector3.up * 0.95f;
                for (int k = 0; k < MoonLock.Points; k++)
                {
                    float u = k / (MoonLock.Points - 1f);
                    r.p[k] = Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(b, c, u), u) + Vector3.up * (0.05f * Mathf.Sin(run.water * 1.6f + u * 5f + i * 2f) * (1f - u));
                }
                r.Lay(0.30f, eye);
                float since = run.clock - run.legAt[i];
                r.light.block.SetFloat(KeepFrontId, Kit.EaseOut(since / 0.10f) * 1.02f);
                r.light.block.SetFloat(KeepBackId, run.cut >= 0f ? 0.42f + ShadeEase(0f, 0.22f, run.cut - 0.03f * i) : ShadeEase(0.05f, 1.0f, since) * 0.42f);
                MoonShow(r.light, run.cut > 0.30f ? 0f : left, run.water);
            }
        }

        /// <summary>He leaves <paramref name="from"/>: himself as he stood there, and again over the corner of the L, rearing.</summary>
        void LeaveGhosts(MoonRun run, Vector3 from, Vector3 corner, float aside, float along)
        {
            var skin = DrawnSkin(run.who.Pawn);
            if (skin == null) return;
            var mesh = new Mesh { name = "Knight moon (himself)", hideFlags = HideFlags.HideAndDontSave };
            skin.BakeMesh(mesh, true);
            mesh.RecalculateBounds();
            run.bodies.Add(mesh);
            // (By the drawn body's own middle and foot: his bodies may be gone from here already, the picture is not.)
            var t = skin.transform;
            var m = Matrix4x4.TRS(t.position, t.rotation, t.lossyScale);
            Bounds b = mesh.bounds;
            Vector3 middle = m.MultiplyPoint3x4(b.center);
            float foot = float.MaxValue;
            for (int i = 0; i < 8; i++)
                foot = Mathf.Min(foot, m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))).y);
            Vector3 side = Vector3.Cross(Vector3.up, run.way);
            for (int i = 0; i < 2; i++)
            {
                bool over = i == 1;
                Vector3 to = over ? corner + Vector3.up * 0.42f : from;
                Vector3 shift = new Vector3(to.x - middle.x, to.y - foot, to.z - middle.z), centre = middle + shift;
                Quaternion rear = over ? Quaternion.AngleAxis(30f * Mathf.Sign(aside), Vector3.up) * Quaternion.AngleAxis(-15f, side) : Quaternion.identity;
                float lean = (run.ghosts.Count & 1) == 0 ? 1f : -1f;
                var g = new MoonGhost
                {
                    at = centre + rear * (t.position - middle), turn = rear * t.rotation, scale = t.lossyScale,
                    normal = (Vector3.up * 0.82f + side * (0.52f * lean)).normalized, along = over ? along + SwordFightSkills.Third.knightAhead : along,
                    since = over ? -0.03f : 0f, most = over ? 0.62f : 0.88f,
                };
                g.slip = Vector3.Cross(g.normal, run.way).normalized * lean;
                if (g.slip.y > 0f) g.slip = -g.slip;   // it slides down
                g.plane = -Vector3.Dot(g.normal, centre + Vector3.up * 0.06f);
                g.upper = new KeepLight(kit, matMoonGhost, mesh, "Knight moon (himself)");
                g.lower = new KeepLight(kit, matMoonGhost, mesh, "Knight moon (himself, cut)");
                foreach (var l in new[] { g.upper, g.lower }) l.block.SetVector(MoonWayId, run.way * 0.8f + Vector3.up * 0.55f + side * 0.45f);
                run.ghosts.Add(g);
            }
        }

        void StepMoonGhosts(MoonRun run, float left, float d)
        {
            foreach (var g in run.ghosts)
            {
                g.since += d;
                float cut = run.cut < 0f ? -1f : run.cut - 0.10f * Mathf.Clamp01(g.along / Mathf.Max(0.1f, run.Total));
                float shown = Mathf.Clamp01(g.since / 0.03f) * g.most * left, eaten = 0.10f + ShadeEase(0.1f, 1.2f, g.since) * 0.10f;
                bool two = cut >= 0f;
                if (two)
                {
                    eaten = Mathf.Lerp(eaten, 1.25f, ShadeEase(0.06f, 0.42f, cut));
                    if (cut > 0.46f) shown = 0f;
                }
                float slid = two ? Kit.EaseOut(cut / 0.34f) : 0f;
                Vector3 off = g.slip * (0.36f * slid) + g.normal * (0.05f * slid);
                LayGhost(g.upper, g, off, two ? 1f : 0f, g.plane - Vector3.Dot(g.normal, off), eaten);
                MoonShow(g.upper, shown, run.water);
                LayGhost(g.lower, g, Vector3.zero, -1f, g.plane, eaten);
                MoonShow(g.lower, two ? shown : 0f, run.water);
            }
        }

        static void LayGhost(KeepLight l, MoonGhost g, Vector3 off, float kind, float plane, float eaten)
        {
            if (l.t == null) return;
            l.t.SetPositionAndRotation(g.at + off, g.turn);
            l.t.localScale = g.scale;   // the bake leaves the renderer's own scale out (the pieces' is 100)
            l.block.SetVector(MoonPlaneId, new Vector4(g.normal.x, g.normal.y, g.normal.z, plane));
            l.block.SetFloat(ThirdKindId, kind);
            l.block.SetFloat(KeepBackId, eaten);
        }

        // ---------------------------------------------------------------- what his hooves threw up

        void ThrowMoonBits(MoonRun run, Vector3 at)
        {
            for (int i = 0; i < 9; i++)
            {
                float a = i * 137.5f + Random.Range(-20f, 20f);
                Vector3 way = Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward, from = at + way * Random.Range(0.12f, 0.46f);
                if (!OnBoard(from)) continue;
                bool bright = i % 3 == 2;
                var b = new ShadeBit
                {
                    at = from + Vector3.up * 0.03f, way = way, axis = Random.onUnitSphere, spin = Random.Range(240f, 760f), dist = at.y,
                    size = bright ? new Vector3(0.016f, 0.016f, Random.Range(0.06f, 0.11f)) : new Vector3(Random.Range(0.025f, 0.06f), Random.Range(0.015f, 0.025f), Random.Range(0.05f, 0.12f)),
                    speed = way * Random.Range(1.2f, 3.4f) + Vector3.up * Random.Range(3.2f, 7.6f),
                };
                b.prop = new Kit.Prop(kit, kit.RoundBox(new Vector3(1f, 0.3f, 1.4f), 0.05f), ChipsOf(bright ? MoonBronze : FloorWood(from), Random.Range(0.75f, 1.05f)), "Knight moon (splinter)", null, ChipMaterial()) { inkWidth = 0f };
                b.prop.Show(false);
                run.bits.Add(b);
                run.fx.props.Add(b.prop);   // (it goes with the rest)
            }
        }

        /// <summary>They leave the floor, hang, and drop when time runs again.</summary>
        void StepMoonBits(MoonRun run, float pace, float d)
        {
            float gone = Mathf.Max(run.cut, run.broken), size = gone < 0f ? 1f : 1f - ShadeEase(0.7f, 1.2f, gone);
            foreach (var b in run.bits)
            {
                b.lift += d;   // (its own age)
                float own = d * (run.Open ? Mathf.Max(pace, 1f - ShadeEase(0.02f, 0.10f, b.lift)) : 1f);
                b.speed += Physics.gravity * own;
                b.at += b.speed * own;
                b.turned += b.spin * own;
                if (b.at.y < b.dist + 0.015f && b.speed.y < 0f)
                {
                    b.at.y = b.dist + 0.015f;
                    b.speed = new Vector3(b.speed.x * 0.4f, -b.speed.y * 0.22f, b.speed.z * 0.4f);
                    b.spin *= 0.3f;
                }
                bool on = size > 0.02f && OnBoard(b.at);
                b.prop.Show(on);
                if (!on) continue;
                b.prop.t.SetPositionAndRotation(b.at, Quaternion.AngleAxis(b.turned, b.axis) * Quaternion.LookRotation(b.way));
                b.prop.t.localScale = b.size * size;
                b.prop.Apply();
            }
        }

        // ---------------------------------------------------------------- the moon

        void StepMoonDisc(MoonRun run, Vector3 eye, float hops, float end, float left, float d)
        {
            if (run.at.Count == 0) { MoonShow(run.disc, 0f, run.water); return; }
            // Up behind him with the last leap; full as the path is cut.
            float from = hops - SwordFightSkills.Third.knightHopTime * 0.6f, up = Mathf.Clamp01((run.clock - from) / 0.2f), split = run.cut < 0f ? 0f : Kit.EaseOut((run.cut - 0.02f) / 0.55f);
            Vector3 foot = run.at[run.at.Count - 1], away = foot - eye;
            away.y = 0f;
            away = away.sqrMagnitude > 1e-4f ? away.normalized : run.way;
            Vector3 centre = foot + away * 0.85f + Vector3.up * Mathf.Lerp(1.05f, 1.62f, Kit.EaseOut(up));
            Vector3 look = centre - eye;
            look.y *= 0.55f;
            if (run.disc.t != null)
            {
                run.disc.t.SetPositionAndRotation(centre, Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look : run.way, Vector3.up));
                run.disc.t.localScale = Vector3.one * (2f * 1.8f * 1.02f * Mathf.Lerp(0.72f, 1f, Kit.EaseOut(up)));
            }
            run.disc.block.SetFloat(ThirdFillId, Mathf.Lerp(0.05f, 1f, Mathf.InverseLerp(from, end - 0.03f, run.clock)));
            run.disc.block.SetFloat(MoonCutId, run.cut < 0f ? 0f : Mathf.Max(0.004f, split * 0.62f));
            MoonShow(run.disc, up * left * (run.cut < 0f ? 1f : 1f - ShadeEase(0.12f, 0.50f, run.cut)), run.water);
        }

        // ---------------------------------------------------------------- time seems to run slowly

        /// <summary>The night on this screen, whoever's it is: the newest one's only.</summary>
        void StepMoonNight(MoonRun run, float end, float d)
        {
            float want = run.Open ? ShadeEase(0f, 0.14f, run.clock) * (1f - ShadeEase(end - 0.10f, end, run.clock)) : 0f;
            run.night = Mathf.MoveTowards(run.night, want, d * 9f);
            var cam = ViewCamera;
            bool on = cam != null && run.night > 0.004f && moonRuns[moonRuns.Count - 1] == run;
            if (on && run.dark == null) run.dark = new KeepLight(kit, matMoonNight, kit.meshQuad, "Knight moon (night)");
            if (run.dark == null || run.dark.t == null) return;
            if (on)
            {
                // Hung on the camera, so nothing that moves the camera after this leaves it behind.
                if (run.dark.t.parent != cam.transform) run.dark.t.SetParent(cam.transform, false);
                float near = cam.nearClipPlane + 0.03f, tall = 2f * near * Mathf.Tan(Mathf.Min(140f, cam.fieldOfView + 20f) * 0.5f * Mathf.Deg2Rad);
                run.dark.t.localPosition = Vector3.forward * near;
                run.dark.t.localRotation = Quaternion.identity;
                run.dark.t.localScale = new Vector3(tall * Mathf.Max(cam.aspect, 16f / 9f) * 1.1f, tall, 1f);
                run.dark.block.SetFloat(MoonPowerId, run.night * MoonNightMost);
            }
            MoonShow(run.dark, on ? 1f : 0f, run.water);
        }

        /// <summary>The view drawn in a little while it lasts (degrees; StepView).</summary>
        float MoonPull() => shake && moonRuns.Count > 0 ? MoonPullMost * moonRuns[moonRuns.Count - 1].night : 0f;

        /// <summary>The others' pictures may fall behind now (SwordSlowLook): some knight's path is laid or waiting, and none is being cut
        /// or about to be.</summary>
        internal bool MoonHolds()
        {
            bool holds = false;
            foreach (var r in moonRuns)
            {
                if (r.broken >= 0f || r.cut > 0.10f) continue;
                if (r.cut >= 0f || r.clock >= MoonEnd - MoonRelease) return false;
                holds |= r.clock >= 0f;
            }
            return holds;
        }

        /// <summary>He is one who leaps in it: his own picture is never behind.</summary>
        internal bool MoonMoves(RagdollPawn pawn)
        {
            foreach (var r in moonRuns) if (r.Open && r.who != null && r.who.Pawn == pawn) return true;
            return false;
        }

        // ---------------------------------------------------------------- the moments (OnThirdPieceFx)

        /// <summary>One knight's move made: its two legs join the path.</summary>
        void KnightMoonHopFx(SfFxEvent e)
        {
            if (e.by == null || e.by.Pawn == null || !MoonReady()) return;
            var T = SwordFightSkills.Third;
            // (2027-01-01) The wire carries no size below nothing: a move to its left (-) comes as 0 on a joining PC. Drawn with that 0
            // its second leg was missing there, a slant in place of the L.
            float aside = e.size > 0.01f ? e.size : -T.knightAside;
            Vector3 f = Kit.FlatDir(e.dir, Vector3.forward), side = Vector3.Cross(Vector3.up, f), to = e.at, corner = to - side * aside, from = corner - f * T.knightAhead;
            corner.y = from.y = to.y;
            var run = MoonRunOf(e.by);
            if (run != null && e.order == 0 && run.at.Count > 0) { run.broken = 0f; run = null; }   // (the end of the last one never came)
            if (run == null) run = StartMoon(e.by, f, e.order * T.knightHopTime);
            if (run.at.Count >= 7) return;
            run.way = f;
            run.clock = Mathf.Max(run.clock, 0f);
            if (run.at.Count == 0) { run.at.Add(from); run.along.Add(0f); }
            else from = run.at[run.at.Count - 1];
            float along = run.Total;
            run.at.Add(corner); run.along.Add(along + Vector3.Distance(from, corner));
            run.at.Add(to); run.along.Add(run.Total + Vector3.Distance(corner, to));
            run.legAt.Add(run.clock);
            run.locks.Add(new MoonLock(kit, matMoonRibbon));
            LeaveGhosts(run, from, corner, aside, along);
            ThrowMoonBits(run, to);
            DustSpread(to, 6, 0.55f, 0.15f, FloorWood(to));
            SparkLight(to + Vector3.up * 0.9f, 1.8f, 0.22f, 3.2f, MoonBronze);
            Shake(e.by.Pawn, null, 0.035f, 4);
        }

        /// <summary>The path is cut (at once if its moment is here, else when its time is out).</summary>
        void KnightMoonCutFx(SfFxEvent e)
        {
            var run = e.by != null ? MoonRunOf(e.by) : null;
            if (run != null) CutMoon(run);
        }

        void CutMoon(MoonRun run)
        {
            if (!run.Open) return;
            run.cut = 0f;
            run.clock = Mathf.Max(run.clock, MoonEnd);
            // What hung in the air is thrown on by it.
            foreach (var b in run.bits) b.speed += b.way * Random.Range(1.2f, 3f) + Vector3.up * Random.Range(1.5f, 4f);
            if (run.at.Count >= 3)
            {
                run.sheetMesh = MoonSheetMesh(run, 1.75f);
                run.sheet = new KeepLight(kit, matMoonSheet, run.sheetMesh, "Knight moon (cut)");
                run.sheet.block.SetFloat(MoonTotalId, run.Total);
                for (int i = 1; i < run.at.Count; i += 2)
                {
                    Vector3 p = Vector3.Lerp(run.at[i], run.at[i - 1], 0.4f);
                    SparkLight(p + Vector3.up * 0.95f, 2.4f, 0.20f, 3.6f, MoonBronze);
                    StoneGrit(p + Vector3.up * 0.05f, Vector3.up, 6, 4.2f, FloorWood(p));
                    DustSpread(p, 5, 0.6f, 0.14f, FloorWood(p));
                }
            }
            if (run.who == null || run.who.Pawn == null) return;
            Shake(run.who.Pawn, null, 0.11f, 9);
            Punch(run.who.Pawn, null, 3f, 11);
        }

        /// <summary>Struck by it: a sickle of the moon on the body.</summary>
        void KnightMoonHitFx(SfFxEvent e)
        {
            RealHit(e, 3, 0.12f);
            if (e.target == null || !MoonReady()) return;
            var pawn = e.target;
            var slash = new KeepLight(kit, matMoonSlash, kit.meshQuad, "Knight moon (struck)");
            float tilt = Random.Range(-28f, 28f) + (e.order % 2 == 0 ? 0f : 180f);
            var fx = kit.Run(0.42f, (x, d) =>
            {
                if (pawn == null || slash.t == null) return false;
                Vector3 at = pawn.bodies[(int)BodyId.Chest].transform.position + Vector3.up * 0.08f, look = at - Eye;
                if (look.sqrMagnitude < 0.01f) return true;
                slash.t.SetPositionAndRotation(at - look.normalized * 0.5f, Quaternion.LookRotation(look) * Quaternion.Euler(0f, 0f, tilt));
                slash.t.localScale = Vector3.one * Mathf.Lerp(1.3f, 1.65f, Kit.EaseOut(x.age / 0.3f));
                slash.block.SetFloat(KeepFrontId, Kit.EaseOut(x.age / 0.08f) * 1.05f);
                slash.block.SetFloat(KeepBackId, ShadeEase(0.10f, 0.40f, x.age) * 1.2f);
                MoonShow(slash, 1f, x.age);
                return true;
            });
            fx.end = slash.Destroy;
        }
    }
}
