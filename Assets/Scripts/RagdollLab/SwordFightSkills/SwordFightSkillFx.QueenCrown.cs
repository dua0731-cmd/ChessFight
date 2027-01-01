using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 왕관 검진 (개편판, the queen's F) as it is seen since 2026-12-31 (the user: "왕관 검진 이펙트가 너무 밑밑하고 f를 누르면
    /// 천천히 돌아가는 칼과 상대가 다가오면 그 특정 칼이 상대를 때리는 연출", then "실제 칼로 해서 금색 입혀주고 바닥 이펙트가 소드파이트
    /// 같은 느낌이아니야", "칼이 바닥에 긁히면서 지나가야 해 그에따른 체스 바닥에 잔 금").
    /// <list type="bullet">
    /// <item>F: eight of her own sword, in gold, come together in the air round her one after another, blade up, as a crown's
    /// points (the user, later the same day: "칼날이 위로 가게");</item>
    /// <item>they go slowly round over the floor and leave nothing on it ("칼 자루가 바닥에 끌려 다니면 안돼 바닥에 잔기스는 생기면
    /// 안되고");</item>
    /// <item>an enemy that comes on wakes the sword nearest it: it leans back from them, its edge to them, its stroke of the
    /// circle lights up;</item>
    /// <item>one that comes too near, or cuts at her, is struck by that sword: it comes down on them from above and goes to
    /// splinters;</item>
    /// <item>the star: the blades that are left tip over outward, their points to the floor, the lanes running out before them;
    /// then, and only then, the board is cut: a circle where they stood, and a groove down each lane under the blade that goes
    /// along it ("발사 할 때 원형과 그쪽으로 가는 칼만 잔기스", "칼 날이 바닥을 향하게 해서 긁어야 해"), to where its reach ends, and it
    /// stands there in the board by its point a moment.</item>
    /// </list>
    /// The grooves and cracks stay a little, then close (<see cref="CrownMarks"/>). Drawn from the skill's
    /// state and its clock, which every screen has (SwordWire); which sword strikes whom comes with its moment
    /// (QueenCrownParry, order = the sword). What is drawn on the floor is what counts: how near is too near (crownNear), a
    /// lane's width and length (crownHalf, crownReach). Shader: ChessFight/Sword Crown. No sounds yet. Not seen in Unity by the
    /// user yet.
    /// </summary>
    public partial class SwordFightSkillFx
    {
        static readonly int CrownHeatId = Shader.PropertyToID("_Heat"), CrownSizeId = Shader.PropertyToID("_Size"), CrownHalfId = Shader.PropertyToID("_Half"),
            CrownShow0Id = Shader.PropertyToID("_Show0"), CrownShow1Id = Shader.PropertyToID("_Show1"),
            CrownWake0Id = Shader.PropertyToID("_Wake0"), CrownWake1Id = Shader.PropertyToID("_Wake1"),
            CrownWoodId = Shader.PropertyToID("_Wood"), CrownRoomId = Shader.PropertyToID("_Room"), CrownCloseId = Shader.PropertyToID("_Close"), CrownFoeId = Shader.PropertyToID("_Foe");

        /// <summary>A sword of light: its blade over the guard (m), and how much broader than a real one it is drawn.</summary>
        const float CrownBlade = 1f, CrownBroad = 1.7f;
        /// <summary>How much further out than the strike an enemy wakes a sword (m).</summary>
        const float CrownNotice = 1.7f;
        /// <summary>A strike: from its place to them, till it bites, till it is through them, and until it breaks (s).</summary>
        const float CrownReachThem = 0.06f, CrownBites = 0.085f, CrownAcross = 0.12f, CrownStrikeLife = 0.38f;
        /// <summary>The way to the end of a lane, and how long a sword then stands in the floor (s).</summary>
        const float CrownFlight = 0.18f, CrownStand = 0.34f;
        /// <summary>How long one takes to come together at the start, and how long after the one before (s).</summary>
        const float CrownFall = 0.2f, CrownNext = 0.028f;
        /// <summary>Her sword's size here (0.9 in her hand), how far its hilt's end hangs over the floor as it goes round (m), how
        /// far its point is dipped to the floor as it goes down its lane (degrees under level), and how deep it cuts there (m).</summary>
        const float CrownSize = 1f, CrownHover = 0.24f, CrownDip = 20f, CrownDeep = 0.045f;
        /// <summary>The circle at the start of the lanes is cut round in (s).</summary>
        const float CrownScored = 0.10f;
        /// <summary>How much of a hologram the gold is ("칼에 약간 홀로그램 처리 했으면 좋겠어": a little).</summary>
        const float CrownHolo = 0.75f;
        /// <summary>How far the cracks run from a groove (m): from the circle, and down a lane.</summary>
        const float CrownCrack = 0.21f, CrownLaneCrack = 0.40f;

        Material matCrownBlade, matCrownHalo, matCrownStar, matCrownFloor, matCrownTrail, matCrownGold, matCrownGoldFirst, matCrownScrape, matCrownStab, matCrownGrind, matCrownShade;
        Mesh meshCrownSword, meshCrownShard, meshQueenSword;
        bool crownLooked;

        /// <summary>Where a queen's swords were last drawn (a strike and the flight start from there), which sword it is and
        /// what they have done to the board.</summary>
        sealed class CrownSet
        {
            public Mesh sword;
            public float tip, foot;  // from its origin to its point, and to its hilt's end, m
            public CrownMarks marks;
            public readonly Vector3[] pos = new Vector3[8];
            public readonly Quaternion[] rot = new Quaternion[8];
            public readonly bool[] placed = new bool[8], spent = new bool[8];
        }
        readonly Dictionary<SwordFightSkills, CrownSet> crowns = new Dictionary<SwordFightSkills, CrownSet>();

        bool CrownReady()
        {
            if (crownLooked) return matCrownBlade != null;
            crownLooked = true;
            var shader = Shader.Find("ChessFight/Sword Crown");
            if (shader == null) shader = Resources.Load<Shader>("SwordFightSkillFx/SwordCrown");
            if (shader == null || !shader.isSupported) return false;
            Material Made(string look, int over, bool solid = false)
            {
                var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Sword crown " + look };
                m.EnableKeyword(look);
                m.SetFloat("_Write", solid ? 1f : 0f);
                m.renderQueue = (int)RenderQueue.Transparent + over;
                return m;
            }
            matCrownFloor = Made("CROWN_FLOOR", 11);
            matCrownStab = Made("CROWN_STAB", 12);
            matCrownScrape = Made("CROWN_SCRAPE", 12);
            foreach (var m in new[] { matCrownStab, matCrownScrape }) m.SetFloat("_Push", -2f);
            matCrownScrape.SetTexture("_CrackTex", Resources.Load<Texture2D>("SwordFightSkillFx/SwordCrownCracks"));
            matCrownStab.SetTexture("_CrackTex", Resources.Load<Texture2D>("SwordFightSkillFx/SwordDecreeCracks"));
            matCrownBlade = Made("CROWN_BLADE", 14, true);
            matCrownGold = Made("CROWN_GOLD", 14, true);
            // Its shape goes into the depth first: a hologram is seen through, not into.
            matCrownGoldFirst = Made("CROWN_GOLD", 13, true);
            matCrownGoldFirst.name += " (depth)";
            matCrownGoldFirst.SetFloat("_Mask", 0f);
            foreach (var m in new[] { matCrownGold, matCrownGoldFirst }) m.SetFloat("_Holo", CrownHolo);
            matCrownHalo = Made("CROWN_HALO", 15);
            matCrownGrind = Made("CROWN_GRIND", 16);
            matCrownTrail = Made("CROWN_TRAIL", 16);
            matCrownStar = Made("CROWN_STAR", 17);
            meshCrownSword = CrownSwordMesh();
            meshCrownShard = CrownShardMesh();
            // Its shadow is the plain sword's (hers has 63,000 triangles, and there are eight).
            matCrownShade = new Material(LitMaterials.Lit) { hideFlags = HideFlags.HideAndDontSave, name = "Queen crown shadow" };
            var hers = Resources.Load<GameObject>("SwordFightSwords/" + PieceKind.Queen);
            var shape = hers != null ? hers.GetComponentInChildren<MeshFilter>(true) : null;
            meshQueenSword = shape != null && shape.sharedMesh != null ? shape.sharedMesh : meshCrownSword;
            return true;
        }

        void WarmCrown(System.Action<Material, Mesh> pair)
        {
            if (!CrownReady()) return;
            foreach (var m in new[] { matCrownFloor, matCrownStab, matCrownScrape, matCrownHalo, matCrownGrind, matCrownTrail, matCrownStar }) pair(m, kit.meshQuad);
            pair(matCrownBlade, meshCrownShard);
            pair(matCrownGoldFirst, meshQueenSword);
            pair(matCrownGold, meshQueenSword);
        }

        void DestroyCrownParts()
        {
            foreach (var m in new[] { matCrownBlade, matCrownHalo, matCrownStar, matCrownFloor, matCrownTrail, matCrownGold, matCrownGoldFirst, matCrownScrape, matCrownStab, matCrownGrind, matCrownShade })
                if (m != null) Destroy(m);
            foreach (var m in new[] { meshCrownSword, meshCrownShard }) if (m != null) Destroy(m);   // (her sword's is the model's own)
        }

        // ---------------------------------------------------------------- the meshes

        /// <summary>Flat-faced triangles gathered into a mesh: each face its own corners, so its light breaks at its edges.</summary>
        sealed class CrownFaces
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Color> c = new List<Color>();
            readonly List<int> t = new List<int>();
            public float Broad = 1f;

            public void Tri(Vector3 a, Vector3 b, Vector3 d, Vector2 ua, Vector2 ub, Vector2 ud, float metal, Vector3 middle)
            {
                Vector3 face = Vector3.Cross(b - a, d - a);
                if (face.sqrMagnitude < 1e-12f) return;
                face.Normalize();
                if (Vector3.Dot(face, (a + b + d) / 3f - middle) < 0f) face = -face;
                foreach (var (p, u) in new[] { (a, ua), (b, ub), (d, ud) })
                {
                    t.Add(v.Count);
                    v.Add(new Vector3(p.x * Broad, p.y, p.z * Broad)); n.Add(face); uv.Add(u); c.Add(new Color(metal, 1f, 1f, 1f));
                }
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector2 ua, Vector2 ub, Vector2 ud, Vector2 ue, float metal, Vector3 middle)
            {
                Tri(a, b, d, ua, ub, ud, metal, middle);
                Tri(a, d, e, ua, ud, ue, metal, middle);
            }

            /// <summary>An eight-sided stone.</summary>
            public void Gem(Vector3 at, Vector3 half, float metal, float vAt)
            {
                Vector3[] round = { new Vector3(half.x, 0f, 0f), new Vector3(0f, 0f, half.z), new Vector3(-half.x, 0f, 0f), new Vector3(0f, 0f, -half.z) };
                var u = new Vector2(0f, vAt);
                for (int i = 0; i < 4; i++)
                    foreach (float y in new[] { half.y, -half.y })
                        Tri(at + round[i], at + round[(i + 1) % 4], at + Vector3.up * y, u, u, u, metal, at);
            }

            public Mesh Made(string name)
            {
                var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        /// <summary>The sword this queen holds - her own, or the skin she wears - and how far its point and its hilt's end are
        /// from its origin. Its model stands along +y, its flat to +z (SwordFightPawn.UpdateSwordModel).</summary>
        void CrownModel(SwordFightSkills s, CrownSet set)
        {
            var held = s != null && s.Fighter != null ? s.Fighter.SwordModel : null;
            var shape = held != null ? held.GetComponentInChildren<MeshFilter>(true) : null;
            set.sword = shape != null && shape.sharedMesh != null && s.Piece == PieceKind.Queen ? shape.sharedMesh : meshQueenSword;
            set.tip = Mathf.Max(0.3f, set.sword.bounds.max.y) * CrownSize;
            set.foot = Mathf.Max(0.02f, -set.sword.bounds.min.y) * CrownSize;
        }

        /// <summary>A slender sword, its point up (+y), its guard at the origin, its flat to +z and -z: a diamond blade that
        /// swells once over the guard, a guard with its horns up as a crown's, a stone in it, a round pommel.</summary>
        static Mesh CrownSwordMesh()
        {
            var f = new CrownFaces { Broad = CrownBroad };
            // The blade: height (of its length), half its width, half its thickness (m).
            (float at, float wide, float thick)[] cut =
            {
                (0f, .036f, .016f), (.05f, .046f, .017f), (.15f, .062f, .018f), (.24f, .05f, .016f), (.7f, .044f, .013f), (.86f, .036f, .010f), (1f, 0f, 0f),
            };
            for (int i = 0; i + 1 < cut.Length; i++)
            {
                var a = cut[i]; var b = cut[i + 1];
                Vector3 mid = Vector3.up * ((a.at + b.at) * .5f * CrownBlade);
                for (int s = -1; s <= 1; s += 2)
                    for (int z = -1; z <= 1; z += 2)
                        f.Quad(new Vector3(0f, a.at * CrownBlade, z * a.thick), new Vector3(s * a.wide, a.at * CrownBlade, 0f), new Vector3(s * b.wide, b.at * CrownBlade, 0f),
                            new Vector3(0f, b.at * CrownBlade, z * b.thick), new Vector2(0f, a.at), new Vector2(s, a.at), new Vector2(s, b.at), new Vector2(0f, b.at), 1f, mid);
            }
            // The guard: a horn either side, rising outward to a point.
            (float x, float y, float half)[] horn = { (0f, -.004f, .024f), (.06f, -.004f, .019f), (.115f, .018f, .015f), (.155f, .06f, .003f) };
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i + 1 < horn.Length; i++)
                {
                    var a = horn[i]; var b = horn[i + 1];
                    Vector3 pa = new Vector3(s * a.x, a.y, 0f), pb = new Vector3(s * b.x, b.y, 0f), mid = (pa + pb) * .5f;
                    Vector3[] ra = { Vector3.up * a.half, Vector3.forward * a.half * .8f, Vector3.down * a.half, Vector3.back * a.half * .8f };
                    Vector3[] rb = { Vector3.up * b.half, Vector3.forward * b.half * .8f, Vector3.down * b.half, Vector3.back * b.half * .8f };
                    var u = new Vector2(0f, -.03f);
                    for (int k = 0; k < 4; k++) f.Quad(pa + ra[k], pa + ra[(k + 1) % 4], pb + rb[(k + 1) % 4], pb + rb[k], u, u, u, u, 0f, mid);
                }
            f.Gem(new Vector3(0f, .004f, 0f), new Vector3(.026f, .034f, .036f), 1f, .1f);
            // The grip and the pommel.
            const int Round = 6;
            for (int i = 0; i < Round; i++)
            {
                float a = i * Mathf.PI * 2f / Round, b = (i + 1) * Mathf.PI * 2f / Round;
                Vector3 da = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), db = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
                foreach (var (y0, r0, y1, r1) in new[] { (-.02f, .017f, -.1f, .013f), (-.1f, .013f, -.18f, .016f) })
                    f.Quad(da * r0 + Vector3.up * y0, db * r0 + Vector3.up * y0, db * r1 + Vector3.up * y1, da * r1 + Vector3.up * y1,
                        new Vector2(0f, y0), new Vector2(0f, y0), new Vector2(0f, y1), new Vector2(0f, y1), 0f, Vector3.up * ((y0 + y1) * .5f));
            }
            f.Gem(new Vector3(0f, -.212f, 0f), new Vector3(.034f, .038f, .034f), 0f, -.28f);
            return f.Made("Queen crown sword");
        }

        /// <summary>A splinter, about the size it is scaled to.</summary>
        static Mesh CrownShardMesh()
        {
            var f = new CrownFaces();
            Vector3 a = new Vector3(0f, .5f, 0f), b = new Vector3(.2f, -.3f, .05f), c = new Vector3(-.16f, -.42f, .06f), d = new Vector3(.02f, -.2f, -.14f);
            Vector2 u = new Vector2(0f, .5f), w = new Vector2(.8f, .3f);
            f.Tri(a, b, c, u, w, w, 1f, Vector3.zero);
            f.Tri(a, c, d, u, w, w, 1f, Vector3.zero);
            f.Tri(a, d, b, u, w, w, 1f, Vector3.zero);
            f.Tri(b, c, d, w, w, w, 1f, Vector3.zero);
            return f.Made("Queen crown splinter");
        }

        // ---------------------------------------------------------------- the parts

        static Color CrownLight(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        /// <summary>One part: its own object, its numbers and its colours set each frame (SkillTeamTint reads the colours on
        /// the other side's screens).</summary>
        sealed class CrownPart
        {
            readonly Transform t;
            readonly MeshRenderer r;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            readonly float seed = Random.Range(0f, 40f);
            readonly Kit kit;
            /// <summary>Another piece's colours (the king's counter wears his own): none, the queen's.</summary>
            public Kit.Palette? Wear;

            public CrownPart(Kit kit, Material material, Mesh mesh, string name)
            {
                this.kit = kit;
                var go = new GameObject(name);
                go.transform.SetParent(kit.root, false);
                t = go.transform;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.enabled = false;   // nothing until it is laid and painted
            }

            /// <summary>Drawn with another material first (the same numbers).</summary>
            public void First(Material material) => r.sharedMaterials = new[] { material, r.sharedMaterial };

            MeshRenderer shade;

            /// <summary>A shadow of its own, cast by another, lighter mesh laid where it is.</summary>
            public void Shade(Mesh mesh, Material material, Vector3 scale)
            {
                var go = new GameObject(t.name + " shadow");
                go.transform.SetParent(t, false);
                go.transform.localScale = scale;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                shade = go.AddComponent<MeshRenderer>();
                shade.sharedMaterial = material;
                shade.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                shade.enabled = false;
            }

            public void Set(Vector3 at, Quaternion way, Vector3 scale)
            {
                if (t == null) return;
                t.SetPositionAndRotation(at, way);
                t.localScale = scale;
            }

            /// <summary>Level on the floor, its +y along <paramref name="along"/>.</summary>
            public void Level(Vector3 centre, Vector3 along, float half) =>
                Set(centre, Quaternion.LookRotation(Vector3.up, along), new Vector3(2f * half, 2f * half, 1f));

            /// <summary>Facing the view with its y along <paramref name="axis"/> as far as that allows.</summary>
            public void Face(Vector3 centre, Vector3 axis, Camera cam, float halfWide, float halfHigh)
            {
                Vector3 look = cam != null ? cam.transform.position - centre : Vector3.back;
                look = look.sqrMagnitude > 1e-6f ? look.normalized : Vector3.back;
                Vector3 up = axis - look * Vector3.Dot(axis, look);
                float seen = up.magnitude;   // end on, it is short
                up = seen > 0.02f ? up / seen : Vector3.up;
                Set(centre - look * 0.06f, Quaternion.LookRotation(-look, up), new Vector3(2f * halfWide, 2f * Mathf.Lerp(halfWide, halfHigh, seen), 1f));
            }

            public MaterialPropertyBlock Block => block;

            public void Paint(float alpha, float fill, float undone, float heat, float clock)
            {
                if (r == null) return;
                bool on = alpha > 0.004f;
                if (r.enabled != on) r.enabled = on;
                if (shade != null) shade.enabled = on && undone < 0.4f;
                if (!on) return;
                var pal = Wear ?? kit.queen;
                // (Hers shines more; another's keeps its own depth: the king's is an old gold.)
                bool worn = Wear.HasValue;
                block.SetColor(ThirdEdgeId, worn ? CrownLight(pal.main, 1.4f) : CrownLight(pal.main, 1.5f));
                block.SetColor(ThirdLipId, worn ? CrownLight(pal.light, 1.4f) : CrownLight(Color.Lerp(pal.light, Color.white, 0.4f), 1.75f));
                block.SetColor(ThirdDeepId, CrownLight(pal.deep, 0.5f));
                block.SetFloat(ThirdAlphaId, Mathf.Clamp01(alpha));
                block.SetFloat(ThirdFillId, fill);
                block.SetFloat(ThirdTurnId, undone);
                block.SetFloat(CrownFoeId, kit.OwnerIsFoe ? 1f : 0f);   // (the swords' gold is no colour of light: SkillTeamTint leaves it)
                block.SetFloat(CrownHeatId, heat);
                block.SetFloat(ThirdClockId, clock + seed);
                block.SetFloat(ThirdSeedId, seed);
                r.SetPropertyBlock(block);
            }

            public void Destroy() { if (t != null) Object.Destroy(t.gameObject); }
        }

        /// <summary>What a blade leaves in the air: a strip through where its guard and its tip have been.</summary>
        sealed class CrownRibbon
        {
            readonly GameObject go;
            readonly Mesh mesh = new Mesh { name = "Queen crown trail", hideFlags = HideFlags.HideAndDontSave };
            readonly CrownPaint paint;
            readonly List<(Vector3 low, Vector3 high, float at)> been = new List<(Vector3, Vector3, float)>();
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Color> c = new List<Color>();
            readonly List<int> t = new List<int>();
            readonly float life;

            public CrownRibbon(Kit kit, Material material, float life, string name)
            {
                this.life = life;
                mesh.MarkDynamic();
                go = new GameObject(name);
                go.transform.SetParent(kit.root, false);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                paint = new CrownPaint(kit, r);
            }

            public void Add(Vector3 low, Vector3 high, float now) => been.Add((low, high, now));

            public void Draw(float now, float alpha)
            {
                been.RemoveAll(b => now - b.at > life);
                v.Clear(); uv.Clear(); c.Clear(); t.Clear();
                for (int i = 0; i < been.Count; i++)
                {
                    float x = 1f - Mathf.Clamp01((now - been[i].at) / life);
                    v.Add(been[i].low); v.Add(been[i].high);
                    uv.Add(new Vector2(x, 0f)); uv.Add(new Vector2(x, 1f));
                    c.Add(Color.white); c.Add(Color.white);
                    if (i == 0) continue;
                    int k = i * 2;
                    t.AddRange(new[] { k - 2, k - 1, k, k, k - 1, k + 1 });
                }
                mesh.Clear();
                if (been.Count > 1)
                {
                    mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetColors(c); mesh.SetTriangles(t, 0);
                    mesh.RecalculateBounds();
                }
                paint.Set(been.Count > 1 ? alpha : 0f, now);
            }

            public void Destroy()
            {
                if (go != null) Object.Destroy(go);
                Object.Destroy(mesh);
            }
        }

        /// <summary>A ribbon's colours (its mesh is its own, so it is no <see cref="CrownPart"/>).</summary>
        sealed class CrownPaint
        {
            readonly MeshRenderer r;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            readonly float seed = Random.Range(0f, 40f);
            readonly Kit kit;
            public CrownPaint(Kit kit, MeshRenderer r) { this.kit = kit; this.r = r; }

            public void Set(float alpha, float clock)
            {
                if (r == null) return;
                r.enabled = alpha > 0.004f;
                var pal = kit.queen;
                block.SetColor(ThirdEdgeId, CrownLight(pal.main, 1.5f));
                block.SetColor(ThirdLipId, CrownLight(Color.Lerp(pal.light, Color.white, 0.4f), 1.75f));
                block.SetColor(ThirdDeepId, CrownLight(pal.deep, 0.5f));
                block.SetFloat(ThirdAlphaId, Mathf.Clamp01(alpha));
                block.SetFloat(ThirdClockId, clock);
                block.SetFloat(ThirdSeedId, seed);
                r.SetPropertyBlock(block);
            }
        }

        /// <summary>
        /// What the swords do to the board as they fly: a groove for each down its lane (0..7), the circle they flew from in as
        /// many pieces (8..15), the fine cracks along them, and the cracks out from where a point stopped. All of it lies where it was made,
        /// stays while the swords are there and closes some time after (<see cref="CloseAfter"/>). One mesh, laid anew as the
        /// points go on.
        /// </summary>
        sealed class CrownMarks
        {
            const float Wide = 0.4f, Every = 0.03f, Up = 0.008f, Closing = 0.7f;

            struct Place { public Vector3 at; public float born, along, reach; public bool starts; }
            sealed class Strip
            {
                public readonly List<Place> places = new List<Place>();
                public bool lifted = true, loose;
                public readonly float from = Random.value;
                public float cut;     // m of the board it has cut, in all
            }
            sealed class Hole { public CrownPart part; public float born, half; public Vector3 at; }

            readonly SwordFightSkillFx fx;
            readonly Kit kit;
            readonly GameObject go;
            readonly MeshRenderer r;
            readonly Mesh mesh = new Mesh { name = "Crown scrapes", hideFlags = HideFlags.HideAndDontSave };
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            readonly Strip[] strips = new Strip[16];
            readonly List<Hole> holes = new List<Hole>();
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Vector4> more = new List<Vector4>();
            readonly List<int> t = new List<int>();
            readonly Vector4 wood, room = new Vector4(-1e4f, -1e4f, 1e4f, 1e4f);
            float closes = 20f;
            bool dirty;

            public float Clock { get; private set; }
            public bool Gone { get; private set; }
            public float Cut(int i) => strips[i].cut;

            public CrownMarks(SwordFightSkillFx fx, Vector3 at)
            {
                this.fx = fx;
                kit = fx.kit;
                for (int i = 0; i < strips.Length; i++) strips[i] = new Strip();
                mesh.MarkDynamic();
                go = new GameObject("Crown scrape (floor)");
                go.transform.SetParent(kit.root, false);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = fx.matCrownScrape;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                wood = FloorWood(at);
                var floor = SwordFightEdgeFloor.Current;
                if (floor != null && floor.Found) room = new Vector4(floor.Area.xMin, floor.Area.yMin, floor.Area.xMax, floor.Area.yMax);
                var run = kit.Run(30f, (x, d) => Step(d));
                run.end = () =>
                {
                    Gone = true;
                    foreach (var h in holes) h.part.Destroy();
                    if (go != null) Object.Destroy(go);
                    Object.Destroy(mesh);
                };
            }

            /// <summary>They close <paramref name="after"/> s from now.</summary>
            public void CloseAfter(float after) => closes = Mathf.Min(closes, Clock + after);

            /// <summary>The point of sword <paramref name="i"/> is here now, on the floor or not; <paramref name="born"/>: when, on
            /// <see cref="Clock"/>.</summary>
            public void Drag(int i, Vector3 tip, float born, float reach, bool on)
            {
                var s = strips[i];
                if (!on) { s.lifted = true; return; }
                tip.y += Up;
                var p = s.places;
                if (s.lifted || p.Count == 0)
                {
                    s.lifted = s.loose = false;
                    p.Add(new Place { at = tip, born = born, along = p.Count > 0 ? p[p.Count - 1].along + 0.3f : 0f, starts = true });
                    return;
                }
                // The last place goes along with the point until it is far enough from the one before.
                if (s.loose) p.RemoveAt(p.Count - 1);
                var last = p[p.Count - 1];
                float far = Flat(tip - last.at);
                if (far < 0.002f) { s.loose = false; return; }
                if (!last.starts && p.Count > 1 && Vector3.Angle(Level(tip - last.at), Level(last.at - p[p.Count - 2].at)) > 38f && far > 0.012f)
                {
                    // A sharp turn: a new stroke from here.
                    last.starts = true;
                    p.Add(last);
                }
                s.loose = far < Every;
                // (Short cracks where a stroke begins: they would be cut off across it.)
                float begun = 0f;
                for (int k = p.Count - 1; k >= 0; k--) if (p[k].starts) { begun = last.along + far - p[k].along; break; }
                p.Add(new Place { at = tip, born = born, along = last.along + far, reach = reach * Mathf.Clamp01(begun / 0.22f) });
                if (!s.loose) s.cut += far;
                dirty = true;
            }

            static Vector3 Level(Vector3 d) => new Vector3(d.x, 0f, d.z);
            static float Flat(Vector3 d) => Mathf.Sqrt(d.x * d.x + d.z * d.z);

            /// <summary>A point goes in here: the board cracks out from it.</summary>
            public void Stab(Vector3 at, float half)
            {
                if (!OnBoard(at)) return;
                var part = new CrownPart(kit, fx.matCrownStab, kit.meshQuad, "Crown stab (floor)");
                part.Level(new Vector3(at.x, at.y + Up, at.z), Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up) * Vector3.forward, half);
                part.Block.SetVector(CrownWoodId, wood);
                part.Block.SetVector(CrownRoomId, room);
                holes.Add(new Hole { part = part, born = Clock, half = half, at = at });
            }

            bool Step(float d)
            {
                Clock += d;
                float close = Mathf.Clamp01((Clock - closes) / Closing);
                if (close >= 1f || r == null) return false;
                if (dirty) Lay();
                r.enabled = t.Count > 0;
                var pal = kit.queen;
                block.SetColor(ThirdEdgeId, CrownLight(pal.main, 1.5f));
                block.SetColor(ThirdLipId, CrownLight(Color.Lerp(pal.light, Color.white, 0.4f), 1.75f));
                block.SetColor(ThirdDeepId, CrownLight(pal.deep, 0.5f));
                block.SetFloat(ThirdAlphaId, 1f);
                block.SetFloat(ThirdClockId, Clock);
                block.SetFloat(CrownCloseId, close);
                block.SetVector(CrownWoodId, wood);
                block.SetVector(CrownRoomId, room);
                r.SetPropertyBlock(block);
                foreach (var h in holes)
                {
                    float age = Clock - h.born;
                    h.part.Block.SetVector(CrownSizeId, new Vector4(h.half, h.half * (1f - Mathf.Exp(-age * 16f)) * 1.05f, 0f, 0f));
                    h.part.Block.SetFloat(CrownCloseId, close);
                    h.part.Paint(1f, 1f, 0f, 1.3f * Mathf.Exp(-age * 6f), Clock);
                }
                return true;
            }

            void Lay()
            {
                dirty = false;
                v.Clear(); n.Clear(); uv.Clear(); more.Clear(); t.Clear();
                foreach (var s in strips)
                {
                    var p = s.places;
                    for (int i = 0; i < p.Count; i++)
                    {
                        bool first = p[i].starts, last = i == p.Count - 1 || p[i + 1].starts;
                        if (first && last) { continue; }
                        Vector3 way = Level(p[last ? i : i + 1].at - p[first ? i : i - 1].at).normalized, side = Vector3.Cross(Vector3.up, way);
                        int k = v.Count;
                        for (int j = -1; j <= 1; j += 2)
                        {
                            v.Add(p[i].at + side * (j * Wide));
                            n.Add(side);
                            uv.Add(new Vector2(p[i].along, j * Wide));
                            more.Add(new Vector4(p[i].born, p[i].reach, s.from, 0f));
                        }
                        if (!first) t.AddRange(new[] { k - 2, k - 1, k, k, k - 1, k + 1 });
                    }
                }
                mesh.Clear();
                if (t.Count == 0) return;
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetUVs(1, more); mesh.SetTriangles(t, 0);
                mesh.RecalculateBounds();
            }
        }

        /// <summary>A sword held with its blade along <paramref name="blade"/> and its flat toward <paramref name="flat"/>.</summary>
        static Quaternion CrownHeld(Vector3 blade, Vector3 flat)
        {
            blade = blade.sqrMagnitude > 1e-6f ? blade.normalized : Vector3.up;
            flat -= blade * Vector3.Dot(flat, blade);
            if (flat.sqrMagnitude < 1e-5f) flat = Vector3.Cross(blade, Mathf.Abs(blade.y) < 0.9f ? Vector3.up : Vector3.right);
            return Quaternion.LookRotation(flat.normalized, blade);
        }

        static float CrownBack(float x)
        {
            // Out past its place and back to it.
            x = Mathf.Clamp01(x) - 1f;
            return 1f + 2.4f * x * x * x + 1.4f * x * x;
        }

        // ---------------------------------------------------------------- the hold and the star

        void QueenCrownMarks(SwordFightSkills s)
        {
            if (!s.CrownUp || s.Pawn == null || !CrownReady()) return;
            kit.Keep(s, "queen crown", () => NewCrown(s));
        }

        CrownPart NewCrownSword(CrownSet set, string name)
        {
            var part = new CrownPart(kit, matCrownGold, set.sword, name);
            part.First(matCrownGoldFirst);
            part.Shade(meshCrownSword, matCrownShade, new Vector3(0.6f, set.tip / CrownSize, 0.6f));
            part.Block.SetVector(CrownSizeId, new Vector4(set.tip / CrownSize, 0f, 0f, 0f));
            return part;
        }

        /// <summary>The sparks off a point at <paramref name="tip"/> going <paramref name="along"/> (thrown back from it).</summary>
        void CrownGrind(CrownPart grind, Vector3 tip, Vector3 along, float size, float hard, float clock)
        {
            var cam = ViewCamera;
            Vector3 look = cam != null ? cam.transform.forward : Vector3.forward, right = cam != null ? cam.transform.right : Vector3.right, up = cam != null ? cam.transform.up : Vector3.up;
            // (A hand nearer the eye along its own line of sight: the floor would cut its lower part off.)
            Vector3 eye = cam != null ? Vector3.ClampMagnitude(cam.transform.position - tip, 0.3f) : Vector3.zero;
            along.y = 0f;
            float go = along.magnitude, across = go > 0.01f ? -Vector3.Dot(along / go, right) : 0f;
            grind.Set(tip + eye + up * (0.5f * size), Quaternion.LookRotation(look, up), new Vector3(2f * size, 2f * size, 1f));
            grind.Block.SetVector(CrownSizeId, new Vector4(size, across, Mathf.Clamp01(hard), 0f));
            grind.Paint(hard > 0.02f ? 1f : 0f, 1f, 0f, 0f, clock);
        }

        /// <summary>For the films: how far a sword's lower end is over the floor (m), how much of the board it has cut (m) - 8..15:
        /// its piece of the circle - and whether it is over the board at all.</summary>
        internal bool CrownPoint(SwordFightSkills s, int i, out float over, out float cut, out bool on)
        {
            over = cut = 0f; on = false;
            if (s == null || !crowns.TryGetValue(s, out var set) || !set.placed[i & 7]) return false;
            Vector3 up = set.rot[i & 7] * Vector3.up, foot = set.pos[i & 7] - up * set.foot, tip = set.pos[i & 7] + up * set.tip, low = foot.y < tip.y ? foot : tip;
            over = low.y - Kit.FloorUnder(low, 1.5f).y;
            cut = set.marks != null ? set.marks.Cut(i) : 0f;
            on = OnBoard(low);
            return true;
        }

        Kit.Fx NewCrown(SwordFightSkills owner)
        {
            var f = new Kit.Fx();
            Vector3 hips = owner.Pawn.Hips.position, dir = Kit.FlatDir(owner.Dir, Vector3.forward), floorAt = Kit.FloorUnder(hips, 1.5f);
            var set = crowns[owner] = new CrownSet { marks = new CrownMarks(this, floorAt) };
            CrownModel(owner, set);
            var swords = new CrownPart[8];
            var halos = new CrownPart[8];
            for (int i = 0; i < 8; i++)
            {
                swords[i] = NewCrownSword(set, "Queen crown (sword)");
                halos[i] = new CrownPart(kit, matCrownHalo, kit.meshQuad, "Queen crown (its light)");
            }
            var circle = new CrownPart(kit, matCrownFloor, kit.meshQuad, "Queen crown (circle)");
            circle.Block.SetVector(CrownRoomId, CrownRoom());
            var lampGo = new GameObject("Queen crown (lamp)");
            lampGo.transform.SetParent(kit.root, false);
            var lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.shadows = LightShadows.None;
            lamp.range = 3.4f;
            lamp.intensity = 0f;
            var shown = new float[8];
            var wake = new float[8];
            var wakeTo = new float[8];
            var prey = new Vector3[8];
            var was = new Vector3[8];     // each hilt's end, a frame ago
            var going = new Vector3[8];   // and how it goes (m/s, smoothed)
            float t = owner.StageTime, released = -1f;
            float Lands(int i) => 0.02f + i * CrownNext + CrownFall;
            f.end = () =>
            {
                for (int i = 0; i < 8; i++) { swords[i].Destroy(); halos[i].Destroy(); }
                circle.Destroy();
                if (lampGo != null) Destroy(lampGo);
            };
            f.step = (x, d) =>
            {
                var T = SwordFightSkills.Third;
                var cam = ViewCamera;
                bool held = owner != null && owner.Pawn != null && kit.Held(x) && owner.CrownUp;
                if (!held && released < 0f)
                {
                    released = x.age;
                    // As they fly the moment draws them (QueenCrownBurstFx). Struck out of it, she loses them where they are.
                    bool flew = owner != null && owner.Stage == SfStage.Recovery;
                    for (int i = 0; i < 8; i++)
                    {
                        if (shown[i] <= 0.2f || set.spent[i]) continue;
                        if (!flew) CrownBreak(set.pos[i], set.rot[i], Vector3.up * 0.6f, 4);
                        set.spent[i] = true;
                    }
                    set.marks.CloseAfter(flew ? 1.9f : 0.7f);
                }
                float left = released < 0f ? 1f : 1f - Mathf.Clamp01((x.age - released) / 0.16f);
                if (left <= 0f) return false;

                t += d;
                int mask = 0;
                if (held)
                {
                    // The clock is the skill's; between two words of the host's it runs on by itself.
                    t = Mathf.Abs(owner.StageTime - t) > 0.12f ? owner.StageTime : Mathf.MoveTowards(t, owner.StageTime, d * 0.5f);
                    mask = owner.CrownSwords;
                    dir = Kit.FlatDir(owner.Dir, dir);
                    hips = Vector3.Lerp(hips, owner.Pawn.Hips.position, 1f - Mathf.Exp(-22f * d));
                }
                float star = Mathf.Clamp01((t - T.crownHold) / Mathf.Max(0.05f, T.crownStar));
                floorAt = held && star > 0f ? owner.Point : Kit.FloorUnder(hips, 1.5f);
                float turned = SwordFightSkills.CrownTurned(t);
                Vector3 along = Quaternion.AngleAxis(turned, Vector3.up) * dir;

                // Who comes near wakes the sword that would strike them.
                for (int i = 0; i < 8; i++) wakeTo[i] = 0f;
                if (held && star <= 0f)
                    foreach (var o in SwordFightSkills.All)
                    {
                        if (o == null || o.Pawn == null || o.Fighter == null || !o.Fighter.Alive || o.Pawn.Team == owner.Pawn.Team || o.Submerged || o.Pawn.State != PawnState.Active) continue;
                        Vector3 away = o.Pawn.Hips.position - owner.Pawn.Hips.position;
                        away.y = 0f;
                        float near = DarkEase(T.crownNear + CrownNotice, T.crownNear + 0.15f, away.magnitude);
                        if (near <= 0f) continue;
                        int i = SwordThird.CrownNearest(mask, turned, Vector3.SignedAngle(dir, away, Vector3.up));
                        if (i < 0 || near <= wakeTo[i]) continue;
                        wakeTo[i] = near;
                        prey[i] = o.Pawn.bodies[(int)BodyId.Chest].transform.position;
                    }

                float most = 0f, open = DarkEase(0f, 0.62f, star), back = DarkEase(0.55f, 1f, star);
                for (int i = 0; i < 8; i++)
                {
                    bool there = !set.spent[i] && (!held || (mask & (1 << i)) != 0);
                    float fall = Mathf.Clamp01((t - Lands(i) + CrownFall) / CrownFall);
                    shown[i] = there ? (fall > 0f ? 1f : 0f) : Mathf.MoveTowards(shown[i], 0f, d * (set.spent[i] ? 60f : 14f));
                    wake[i] = Mathf.MoveTowards(wake[i], wakeTo[i], d * (wakeTo[i] > wake[i] ? 7f : 3.5f));
                    most = Mathf.Max(most, wake[i]);
                    Vector3 way = SwordFightSkills.CrownWay(along, i);
                    // Its hilt's end hangs over the ring, clear of the floor; in the star it comes up as the blade tips over, till
                    // its point is just off the floor, a little out, and is drawn back to fly.
                    float hangs = CrownHover + 0.022f * Mathf.Sin(x.age * 2.3f + i * 1.9f), dip = CrownDip * Mathf.Deg2Rad;
                    Vector3 tip = new Vector3(hips.x, floorAt.y + Mathf.Lerp(hangs, (set.tip + set.foot) * Mathf.Sin(dip) + 0.08f, open), hips.z)
                        + way * (T.crownRing + 0.12f * open - 0.26f * back);
                    Vector3 went = d > 1e-5f && was[i] != Vector3.zero ? (tip - was[i]) / d : Vector3.zero;
                    went.y = 0f;
                    was[i] = tip;
                    going[i] = Vector3.Lerp(going[i], Vector3.ClampMagnitude(went, 6f), 1f - Mathf.Exp(-12f * d));
                    float speed = going[i].magnitude;
                    // Blade up, leaning out and a little into its way: a crown opening upward.
                    Vector3 blade = Vector3.up + way * 0.24f + going[i] * (0.26f / Mathf.Max(0.85f, speed));
                    // At whoever comes: drawn back from them to strike, its edge to them.
                    float k = DarkEase(0f, 1f, wake[i]);
                    Vector3 at = Kit.FlatDir(prey[i] - tip, way);
                    if (k > 0f) blade = Vector3.Slerp(blade.normalized, (Vector3.up - at * 0.42f).normalized, k);
                    // The star: tipped over outward along its ray, its point to the floor.
                    if (open > 0f) blade = Vector3.Slerp(blade.normalized, way * Mathf.Cos(dip) - Vector3.up * Mathf.Sin(dip), open);
                    // It shudders as it wakes, and before it flies.
                    float shiver = 0.030f * Mathf.Max(0f, k - 0.4f) + 0.035f * back, beat = x.age * 31f + i * 7.3f;
                    blade = blade.normalized + new Vector3(Mathf.PerlinNoise(beat, 0.3f) - 0.5f, 0f, Mathf.PerlinNoise(0.7f, beat) - 0.5f) * (2f * shiver);
                    blade.Normalize();
                    // It rises a hand's breadth as it comes together, turning once: a little too far, and back.
                    float rise = 1f - (1f - fall) * (1f - fall);
                    Vector3 pos = tip + blade * set.foot + Vector3.up * ((rise - 1f) * 0.18f + 0.05f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((fall - 0.55f) / 0.45f)));
                    Vector3 flat = Vector3.Slerp(way, Vector3.Cross(Vector3.up, at), k);
                    if (open > 0f) flat = Vector3.Slerp(flat, Vector3.Cross(Vector3.up, way), open);
                    var rot = CrownHeld(blade, Quaternion.AngleAxis(150f * (1f - fall), blade) * flat);
                    if (!set.spent[i]) { set.pos[i] = pos; set.rot[i] = rot; set.placed[i] = true; }

                    float hot = Mathf.Max(wake[i], back) + 0.9f * Mathf.Clamp01(1f - (t - Lands(i)) / 0.25f) * (fall >= 1f ? 1f : 0f);
                    swords[i].Set(pos, rot, Vector3.one * CrownSize);
                    swords[i].Paint(shown[i] * left > 0.5f ? 1f : 0f, 1f, Mathf.Clamp01(1f - fall * 1.08f), hot, x.age);
                    halos[i].Face(pos + blade * (set.tip * 0.42f), blade, cam, 0.20f, 0.50f);
                    halos[i].Paint(shown[i] * left * Mathf.Clamp01(hot) * (fall >= 1f ? 0.5f : 0f), 1f, 0f, hot, x.age);
                }

                float formed = DarkEase(0f, 0.16f, t), half = T.crownReach * 1.06f;
                circle.Block.SetVector(CrownShow0Id, new Vector4(shown[0], shown[1], shown[2], shown[3]));
                circle.Block.SetVector(CrownShow1Id, new Vector4(shown[4], shown[5], shown[6], shown[7]));
                circle.Block.SetVector(CrownWake0Id, new Vector4(wake[0], wake[1], wake[2], wake[3]));
                circle.Block.SetVector(CrownWake1Id, new Vector4(wake[4], wake[5], wake[6], wake[7]));
                circle.Block.SetVector(CrownSizeId, new Vector4(half, T.crownRing, Mathf.Max(0.01f, T.crownNear), T.crownReach));
                circle.Block.SetFloat(CrownHalfId, T.crownHalf);
                circle.Level(floorAt + Vector3.up * 0.012f, along, half);
                circle.Paint(left * formed, star, 0f, 0f, x.age);

                if (lamp != null)
                {
                    lamp.color = PieceColors(PieceKind.Queen).main;
                    lampGo.transform.position = floorAt + Vector3.up * 0.45f;
                    lamp.intensity = (0.30f * formed + 0.3f * most + 0.5f * star) * left * GameSettings.FlashScale;
                }
                return true;
            };
            return f;
        }

        static Vector4 CrownRoom()
        {
            var floor = SwordFightEdgeFloor.Current;
            return floor != null && floor.Found ? new Vector4(floor.Area.xMin, floor.Area.yMin, floor.Area.xMax, floor.Area.yMax) : new Vector4(-1e4f, -1e4f, 1e4f, 1e4f);
        }

        /// <summary>Crumbs of the board, off a sword's point.</summary>
        void CrownBits(Vector3 at, Vector3 way, int count, float speed)
        {
            var keepA = chipA; var keepB = chipB; float keepShare = chipShare;
            Color c = FloorWood(at);
            chipA = ChipsOf(c); chipB = ChipsOf(c, 0.72f); chipShare = 0.55f;
            WallChips(at + Vector3.up * 0.02f, way, count, speed, 0.6f, 0.008f, 0.030f);
            chipA = keepA; chipB = keepB; chipShare = keepShare;
        }

        // ---------------------------------------------------------------- a sword strikes

        /// <summary>One sword leaves its place in the air: it is at the one it was turned on, comes down on them from above and goes
        /// to splinters; the floor it leaves alone. Whoever came too near, or cut at her (the same blow either way:
        /// SwordFightSkills.CrownBlow).</summary>
        void QueenCrownStrikeFx(SfFxEvent e)
        {
            var by = e.by != null ? e.by.Pawn : null;
            var target = e.target;
            Vector3 toward = Kit.FlatDir(e.dir, Vector3.forward);
            if (!CrownReady() || target == null)
            {
                SparkLight(e.at, 3f, 0.14f, 3f, PieceColors(PieceKind.Queen).main);
                return;
            }
            int n = Mathf.Clamp(e.order, 0, 7);
            CrownSet set = null;
            if (e.by != null) crowns.TryGetValue(e.by, out set);
            if (set == null || set.sword == null) CrownModel(e.by, set = new CrownSet());
            Vector3 startPos = e.at;
            Quaternion startRot = CrownHeld(Vector3.up, Vector3.Cross(Vector3.up, toward));
            if (set.placed[n])
            {
                startPos = set.pos[n];
                startRot = set.rot[n];
                set.spent[n] = true;
            }
            float ground = Kit.FloorUnder(e.at, 1f).y;
            float hand = n % 2 == 0 ? 1f : -1f;
            // Down through them, leaning to one side.
            Vector3 axis = Quaternion.AngleAxis(17f * hand, toward) * Vector3.Cross(Vector3.up, toward);
            Vector3 chest = target.bodies[(int)BodyId.Chest].transform.position;
            var sword = NewCrownSword(set, "Queen crown (striking)");
            var halo = new CrownPart(kit, matCrownHalo, kit.meshQuad, "Queen crown (striking, its light)");
            var trail = new CrownRibbon(kit, matCrownTrail, 0.2f, "Queen crown (its cut)");
            bool landed = false, broke = false;
            float sampled = 0f;

            void At(float age, out Vector3 pos, out Vector3 blade, out Quaternion rot)
            {
                float go = Mathf.Clamp01(age / CrownReachThem);
                go = 1f - (1f - go) * (1f - go);
                float swing = Mathf.Clamp01(age / CrownAcross);
                swing = Mathf.Pow(swing, 1.7f);   // drawn back at first, and down
                float late = Mathf.Max(0f, age - CrownAcross);
                blade = Quaternion.AngleAxis(-(Mathf.Lerp(118f, -14f, swing) - 60f * late), axis) * toward;
                Vector3 to = chest - toward * 0.78f;
                pos = Vector3.Lerp(startPos, to, go) + toward * (0.35f * late);
                // As high as it hung till it comes down, then as it cuts them through the middle; neither end near the floor.
                float over = Mathf.Lerp(startPos.y - ground, chest.y - ground + 0.10f, Mathf.Clamp01((swing - 0.12f) / 0.45f));
                pos.y = ground + Mathf.Max(over, 0.06f + Mathf.Max(blade.y * set.foot, -blade.y * set.tip));
                rot = Quaternion.Slerp(startRot, CrownHeld(blade, axis), Mathf.Clamp01(age / 0.025f));
                blade = rot * Vector3.up;
            }

            var fx = kit.Run(CrownStrikeLife + 0.16f, (x, d) =>
            {
                if (!landed && target != null) chest = target.bodies[(int)BodyId.Chest].transform.position;
                // The trail is taken finer than the frames: the whole cut is over in seven of them.
                float until = Mathf.Min(x.age, CrownStrikeLife);
                for (int guard = 0; sampled < until && guard < 24; guard++)
                {
                    sampled = Mathf.Min(until, sampled + 0.006f);
                    At(sampled, out var p, out var b, out _);
                    if (sampled < 0.02f + CrownAcross) trail.Add(p + b * (Mathf.Lerp(1f, 0.45f, sampled / 0.05f) * set.tip), p + b * (set.tip + 0.03f), sampled);
                }
                At(until, out Vector3 pos, out Vector3 blade, out Quaternion rot);
                float undone = Mathf.Clamp01((x.age - CrownAcross - 0.08f) / 0.14f);
                sword.Set(pos, rot, Vector3.one * CrownSize);
                sword.Paint(undone < 1f ? 1f : 0f, 1f, undone, 1.2f * (1f - undone), x.age);
                halo.Face(pos + blade * (set.tip * 0.42f), blade, ViewCamera, 0.30f, 0.55f);
                halo.Paint(0.8f * (1f - undone), 1f, 0f, 1.4f, x.age);
                trail.Draw(x.age, 1f);

                if (!landed && x.age >= CrownBites)
                {
                    landed = true;
                    Vector3 hit = chest - toward * 0.24f + Vector3.up * 0.04f, way = Quaternion.AngleAxis(90f, axis) * toward;
                    CrownFlash(hit, way, 0.8f, 0.18f);
                    SparkLight(hit - toward * 0.2f, 2.6f, 0.12f, 0.8f, PieceColors(PieceKind.Queen).main);
                    HotSparks(hit, toward * 0.8f + Vector3.up * 0.5f, 12, 4.6f);
                    if (target != null)
                    {
                        CutMark(target, hit, -toward, way);
                        CrownChips(target, hit, toward + way * 0.25f + Vector3.up * 0.6f, 8);
                        HitStop(3, by, target);
                        Shake(by, target, 0.11f, 7);
                        Punch(by, target, 2.8f, 10);
                    }
                }
                if (!broke && x.age >= CrownAcross + 0.09f)
                {
                    broke = true;
                    CrownBreak(pos, rot, Vector3.up * 1.2f + toward * 1.4f, 6);
                }
                return true;
            });
            fx.end = () =>
            {
                sword.Destroy();
                halo.Destroy();
                trail.Destroy();
            };
        }

        /// <summary>Chips of the struck piece's own wood.</summary>
        void CrownChips(RagdollPawn of, Vector3 at, Vector3 way, int count)
        {
            var keepA = chipA; var keepB = chipB; float keepShare = chipShare;
            Color c = BodyColor(of);
            chipA = ChipsOf(c); chipB = ChipsOf(c, 0.75f); chipShare = 0.6f;
            WallChips(at, way, count, 3.4f, 0.6f, 0.008f, 0.03f);
            chipA = keepA; chipB = keepB; chipShare = keepShare;
        }

        /// <summary>The flash where a sword of light bites, its long arm the way it cut.</summary>
        void CrownFlash(Vector3 at, Vector3 way, float half, float life, Kit.Palette? wear = null)
        {
            if (!CrownReady()) return;
            var star = new CrownPart(kit, matCrownStar, kit.meshQuad, wear.HasValue ? "King counter (flash)" : "Queen crown (flash)") { Wear = wear };
            var fx = kit.Run(life, (x, d) =>
            {
                star.Face(at, Vector3.Cross(way, ViewCamera != null ? ViewCamera.transform.forward : Vector3.forward), ViewCamera, half, half);
                star.Paint(1f, Mathf.Clamp01(x.age / life), 0f, 0f, x.age);
                return true;
            });
            fx.end = star.Destroy;
        }

        /// <summary>A sword of light broken: splinters off along its blade, cooling as they fall.</summary>
        void CrownBreak(Vector3 pos, Quaternion rot, Vector3 way, int count, Kit.Palette? wear = null, float along = CrownBlade)
        {
            if (!CrownReady()) return;
            var parts = new CrownPart[count];
            var at = new Vector3[count]; var v = new Vector3[count]; var spin = new Vector3[count]; var turn = new Quaternion[count]; var size = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                parts[i] = new CrownPart(kit, matCrownBlade, meshCrownShard, wear.HasValue ? "King counter (splinter)" : "Queen crown (splinter)") { Wear = wear };
                float up = (i + Random.Range(0.1f, 0.9f)) / count;
                at[i] = pos + rot * Vector3.up * (along * up);
                v[i] = way + Random.insideUnitSphere * 1.7f;
                spin[i] = Random.onUnitSphere * Random.Range(240f, 800f);
                turn[i] = rot * Quaternion.Euler(Random.Range(-30f, 30f), Random.Range(0f, 360f), Random.Range(-30f, 30f));
                float s = Random.Range(0.09f, 0.2f);
                size[i] = new Vector3(s * 0.55f, s, s * 0.55f);
            }
            const float Life = 0.42f;
            var fx = kit.Run(Life, (x, d) =>
            {
                float k = Mathf.Clamp01(x.age / Life);
                for (int i = 0; i < count; i++)
                {
                    v[i] += Physics.gravity * (0.7f * d);
                    at[i] += v[i] * d;
                    turn[i] = Quaternion.AngleAxis(spin[i].magnitude * d, spin[i].normalized) * turn[i];
                    parts[i].Set(at[i], turn[i], size[i] * (1f - k * k));
                    parts[i].Paint(1f - k * k * k, 1f, 0f, 1.2f * (1f - k), x.age);
                }
                return true;
            });
            fx.end = () => { foreach (var p in parts) p.Destroy(); };
        }

        // ---------------------------------------------------------------- they fly

        /// <summary>The swords that are left go: a circle is cut into the board where they stood, and each goes down its lane with its
        /// blade to the floor, cutting it open, to where its reach ends (or on into the air past the board's edge); the lanes burn
        /// off behind them.</summary>
        void QueenCrownBurstFx(SfFxEvent e)
        {
            var T = SwordFightSkills.Third;
            var pal = PieceColors(PieceKind.Queen);
            Vector3 along = Kit.FlatDir(e.dir, Vector3.forward);
            int mask = Mathf.Clamp(e.order, 0, 255);
            SparkLight(e.at + Vector3.up * 0.7f, 4.2f, 0.18f, 2f, pal.main);
            if (e.by != null && e.by.Pawn != null)
            {
                Shake(e.by.Pawn, null, 0.11f, 8);
                Punch(e.by.Pawn, null, 3.5f, 12);
            }
            if (!CrownReady() || mask == 0) return;

            const float Burn = 0.5f;
            var lanes = new CrownPart(kit, matCrownFloor, kit.meshQuad, "Queen crown (lanes)");
            Vector4 Bits(int from) => new Vector4((mask >> from) & 1, (mask >> (from + 1)) & 1, (mask >> (from + 2)) & 1, (mask >> (from + 3)) & 1);
            var lanesFx = kit.Run(Burn, (x, d) =>
            {
                float half = e.size * 1.06f;
                lanes.Block.SetVector(CrownSizeId, new Vector4(half, T.crownRing, Mathf.Max(0.01f, T.crownNear), e.size));
                lanes.Block.SetFloat(CrownHalfId, T.crownHalf);
                lanes.Block.SetVector(CrownShow0Id, Bits(0));
                lanes.Block.SetVector(CrownShow1Id, Bits(4));
                lanes.Block.SetVector(CrownWake0Id, Vector4.zero);
                lanes.Block.SetVector(CrownWake1Id, Vector4.zero);
                lanes.Block.SetVector(CrownRoomId, CrownRoom());
                lanes.Level(e.at + Vector3.up * 0.012f, along, half);
                lanes.Paint(1f, 1f, Mathf.Clamp(x.age / Burn, 0.001f, 1f), 0f, x.age);
                return true;
            });
            lanesFx.end = lanes.Destroy;

            CrownSet set = null;
            if (e.by != null) crowns.TryGetValue(e.by, out set);
            if (set == null || set.sword == null) CrownModel(e.by, set = new CrownSet());
            if (set.marks == null || set.marks.Gone) set.marks = new CrownMarks(this, e.at);
            set.marks.CloseAfter(1.9f);
            CrownScore(set.marks, e.at, along, mask, T.crownRing);
            float level = Mathf.Cos(CrownDip * Mathf.Deg2Rad);
            for (int i = 0; i < 8; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                Vector3 way = SwordFightSkills.CrownWay(along, i), end = e.at + way * e.size;
                Vector3 from = e.at + way * (T.crownRing - 0.14f + (set.tip + set.foot) * level), blade = way;
                if (set.placed[i] && !set.spent[i])
                {
                    Vector3 drawn = set.pos[i] + set.rot[i] * Vector3.up * set.tip;
                    if ((drawn - from).magnitude < 1.2f) { from = drawn; blade = set.rot[i] * Vector3.up; }
                }
                set.spent[i] = true;   // (here before the state is: not drawn twice)
                CrownFly(set, i, e.at + way * T.crownRing, from, blade, way, new Vector3(end.x, e.at.y, end.z));
            }
        }

        /// <summary>The circle they flew from, cut into the board as they go: from each of them round to where the next stood, so it
        /// is whole however many are left.</summary>
        void CrownScore(CrownMarks marks, Vector3 at, Vector3 along, int mask, float ring)
        {
            var first = new List<int>();
            for (int i = 0; i < 8; i++) if ((mask & (1 << i)) != 0) first.Add(i);
            float done = 0f;
            Vector3 On(int i, float arc) => at + Quaternion.AngleAxis(arc, Vector3.up) * SwordFightSkills.CrownWay(along, i) * ring;
            void Cut(float to, float ago)
            {
                for (int k = 0; k < first.Count; k++)
                {
                    int i = first[k], gap = (first[(k + 1) % first.Count] - i + 8) % 8;
                    float whole = 45f * (gap == 0 ? 8 : gap);
                    int steps = Mathf.Max(1, Mathf.CeilToInt((to - done) * whole / 2f));
                    for (int n = done > 0f ? 1 : 0; n <= steps; n++)
                    {
                        float part = Mathf.Lerp(done, to, n / (float)steps);
                        Vector3 p = On(i, whole * part);
                        marks.Drag(8 + i, p, marks.Clock - ago * (1f - n / (float)steps), CrownCrack, OnBoard(p));
                    }
                }
                done = to;
            }
            foreach (int i in first)
            {
                Vector3 p = On(i, 0f), way = SwordFightSkills.CrownWay(along, i);
                if (!OnBoard(p)) continue;
                CrownBits(p, Vector3.up - way * 0.3f, 2, 2.4f);
                DustSpread(p, 1, 0.24f, 0.10f, FloorWood(p));
            }
            var fx = kit.Run(CrownScored, (x, d) =>
            {
                float to = Mathf.Clamp01(x.age / CrownScored);
                if (to > done) Cut(to, d);
                return true;
            });
            fx.end = () => { if (done < 1f && !marks.Gone) Cut(1f, 0f); };
        }

        /// <summary>One down its lane: its blade dipped, its point in the floor from <paramref name="from"/> on, till it is at
        /// <paramref name="end"/>; there it stops dead and stands up on it. Its groove begins at the circle
        /// (<paramref name="ring"/>).</summary>
        void CrownFly(CrownSet set, int index, Vector3 ring, Vector3 from, Vector3 held, Vector3 way, Vector3 end)
        {
            var sword = NewCrownSword(set, "Queen crown (flying)");
            var halo = new CrownPart(kit, matCrownHalo, kit.meshQuad, "Queen crown (flying, its light)");
            var grind = new CrownPart(kit, matCrownGrind, kit.meshQuad, "Queen crown (flying, its sparks)");
            var streak = new CrownRibbon(kit, matCrownTrail, 0.17f, "Queen crown (its streak)");
            var marks = set.marks;
            Vector3 side = Vector3.Cross(Vector3.up, way);
            float ground = end.y;
            bool sticks = OnBoard(end), down = false, broke = false;
            float sampled = 0f, thrown = 0f;
            float high = Mathf.Max(0f, from.y - ground);
            from.y = ring.y = ground;
            for (float far = 0f, all = Vector3.Dot(from - ring, way); far < all; far += 0.1f)
                marks.Drag(index, ring + way * far, marks.Clock, CrownLaneCrack, OnBoard(ring + way * far));

            // Its point (on the floor's top while it cuts), and its blade, <age> s after they went.
            void At(float age, out Vector3 tip, out Vector3 blade)
            {
                float u = Mathf.Clamp01(age / CrownFlight), late = Mathf.Max(0f, age - CrownFlight);
                tip = Vector3.Lerp(from, end, u) + Vector3.up * (high * (1f - Mathf.Clamp01(age / 0.03f)));
                float dips = CrownDip;
                if (sticks) dips += 40f * (1f - Mathf.Exp(-late * 15f) * Mathf.Cos(late * 44f));   // stopped dead: its hilt swings up over its point and shakes
                else tip += way * (9f * late) + Vector3.down * (4.9f * late * late);
                Vector3 laid = Quaternion.AngleAxis(dips, side) * way;
                blade = Vector3.Slerp(held, laid, Mathf.Clamp01(age / 0.05f));
            }

            float standing = sticks ? CrownStand : 0.05f;
            var fx = kit.Run(CrownFlight + standing + 0.3f, (x, d) =>
            {
                while (sampled < x.age && sampled < CrownFlight)
                {
                    sampled = Mathf.Min(x.age, Mathf.Min(CrownFlight, sampled + 0.008f));
                    At(sampled, out var p, out _);
                    p.y = ground;
                    bool cuts = OnBoard(p);
                    marks.Drag(index, p, marks.Clock - (x.age - sampled), CrownLaneCrack, cuts);
                    // The light it throws up along the cut, brightest on the board.
                    streak.Add(p + Vector3.up * (cuts ? 0.26f : 0.10f), p + Vector3.up * 0.004f, sampled);
                    if (cuts && sampled - thrown > 0.05f)
                    {
                        thrown = sampled;
                        CrownBits(p, Vector3.up - way * 0.4f, 1, 2.6f);
                        HotSparks(p + Vector3.up * 0.03f, Vector3.up * 0.8f - way, 2, 3.4f);
                    }
                }
                At(x.age, out Vector3 tip, out Vector3 blade);
                float since = x.age - CrownFlight;
                bool on = OnBoard(tip) && (sticks || since < 0f);
                Vector3 floor = new Vector3(tip.x, ground, tip.z);
                if (on) tip.y -= CrownDeep;
                var rot = CrownHeld(blade, side);
                Vector3 pos = tip - blade * set.tip;
                float undone = Mathf.Clamp01((since - standing) / 0.24f), hot = since < 0f ? 1.3f : 1.3f * Mathf.Exp(-since * 5f);
                sword.Set(pos, rot, Vector3.one * CrownSize);
                sword.Paint(undone < 1f ? 1f : 0f, 1f, undone, hot, x.age);
                halo.Face(pos + blade * (set.tip * 0.42f), blade, ViewCamera, 0.22f, 0.52f);
                halo.Paint(Mathf.Clamp01(hot) * (1f - undone), 1f, 0f, 1.2f, x.age);
                CrownGrind(grind, floor, way, 0.62f, !on ? 0f : since < 0f ? 1f : Mathf.Clamp01(1f - since / 0.12f), x.age);
                streak.Draw(x.age, 0.7f);
                if (!down && since >= 0f)
                {
                    down = true;
                    marks.Drag(index, end, marks.Clock, CrownLaneCrack, false);
                    if (sticks)
                    {
                        marks.Stab(end, 0.45f);
                        CrownFlash(end + Vector3.up * 0.06f, side, 0.34f, 0.15f);
                        HotSparks(end + Vector3.up * 0.04f, Vector3.up - way * 0.4f, 4, 2.8f);
                        CrownBits(end, Vector3.up + way * 0.5f, 3, 2.6f);
                        DustSpread(end, 2, 0.3f, 0.16f, FloorWood(end));
                    }
                }
                if (!broke && since >= standing)
                {
                    broke = true;
                    CrownBreak(pos, rot, Vector3.up * 1.1f, 3);
                }
                return true;
            });
            fx.end = () =>
            {
                sword.Destroy();
                halo.Destroy();
                grind.Destroy();
                streak.Destroy();
            };
        }

        /// <summary>One of the flying swords goes through a piece: the hit every real cut is, and the light's own flash.</summary>
        void QueenCrownHitFx(SfFxEvent e)
        {
            RealHit(e, 3, 0.14f);
            if (e.target == null) return;
            Vector3 way = Kit.FlatDir(e.dir, Vector3.forward), at = e.target.bodies[(int)BodyId.Chest].transform.position - way * 0.2f;
            CrownFlash(at, way, 0.85f, 0.2f);
            SparkLight(at, 2.8f, 0.14f, 0.9f, PieceColors(PieceKind.Queen).main);
            HotSparks(at, way + Vector3.up * 0.5f, 10, 5f);
        }
    }
}
