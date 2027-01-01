using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 그림자 비숍 (개편판, the bishop's third skill) as it is seen since 2026-12-31 (the user: "암살자처럼 내려갔다가 밑에 판에 적에서
    /// 조작을 할 수 있게 … 야간 투시경 같이(암살자처럼) 상대 위치가 보이고 멋있는 연출로 땅에서 일어나게 할거야 모든 vfx는 더 멋있게 해줘"):
    /// <list type="bullet">
    /// <item>a hole of shadow opens under him, its strands wind up round him and he goes down into it;</item>
    /// <item>from above only his shadow is left, a hooded shape gliding over the boards (everyone sees it);</item>
    /// <item>his own player goes down with him: shadow shuts over the view, two cuts along the bishop's diagonals open it again, and
    /// the board is seen from below as a polished blade shows it, a sword across each corner - its light and dark squares, the others
    /// silver through it, the square under a foe's feet (filled inside his reach), his own reach on the underside, the ring of it wearing
    /// thin as his time goes (nobody else's screen has any of this);</item>
    /// <item>the spot is fixed: the burst's true reach on the floor, the dark coming up through the boards, the two cuts opening,
    /// the wood round it heaving;</item>
    /// <item>he comes up out of it turning, in a column of shadow, two crescents crossing round him at the reach of the blow, the
    /// boards thrown up; the X stays burnt into the floor for a moment, splinters of silver come down after him.</item>
    /// </list>
    /// Drawn from the skill's state and its clock (every screen has them: SwordWire). The look is ChessFight/Sword Shade in the
    /// silver of the bishop's F and E (the user, 2026-12-31: "비숍 새 스킬이 색이랑 야시경 같은게 잘 안 어울려서 색을 기존 비숍 소드파이트
    /// 스킬 색으로 해주고 야시경을 소드파트 스럽게": it was black smoke and a green pair of goggles). No sounds yet. Not seen in Unity
    /// by the user yet.
    /// </summary>
    public partial class SwordFightSkillFx
    {
        static readonly int ShadePowerId = Shader.PropertyToID("_Power"), ShadeInkId = Shader.PropertyToID("_Ink"),
            ShadeLeftId = Shader.PropertyToID("_Left"), ShadeCloseId = Shader.PropertyToID("_Close"),
            ShadeBoardId = Shader.PropertyToID("_Board"), ShadeZTestId = Shader.PropertyToID("_ZTest");

        /// <summary>The film shows what his own player sees (SwordThirdFilmProbe): the sight, although it has its own camera.</summary>
        internal static bool ShadeThroughFilm;

        /// <summary>The burst's reach as a share of its quads' half side.</summary>
        const float ShadeReach = 0.8f;
        /// <summary>How thick the board is (m): its underside is where his reach is drawn for him.</summary>
        const float BoardThick = 0.6f;

        Material matShadePool, matShadeShadow, matShadeSpot, matShadeRibbon, matShadeCut, matShadeScar, matShadeSight, matShadeOwn, matShadeSeen, matShadeUnder;
        Mesh meshShadeCut;
        bool shadeLooked;

        static readonly string[] ShadeKeys = { "bishop shade 0", "bishop shade 1", "bishop shade 2", "bishop shade 3" };

        /// <summary>The bishop's materials, made once; false if the shader is missing.</summary>
        bool ShadeReady()
        {
            if (shadeLooked) return matShadePool != null;
            shadeLooked = true;
            var shader = Shader.Find("ChessFight/Sword Shade");
            if (shader == null) shader = Resources.Load<Shader>("SwordFightSkillFx/SwordShade");
            if (shader == null || !shader.isSupported) return false;
            Material Made(string look, int queue = -1)
            {
                var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Sword shade " + look };
                m.EnableKeyword(look);
                if (queue < 0) return m;
                m.renderQueue = queue;   // over everything, whatever stands before it
                m.SetFloat(ShadeZTestId, (float)CompareFunction.Always);
                return m;
            }
            matShadePool = Made("SHADE_POOL");
            matShadeShadow = Made("SHADE_SHADOW");
            matShadeSpot = Made("SHADE_SPOT");
            matShadeRibbon = Made("SHADE_RIBBON");
            matShadeCut = Made("SHADE_CUT");
            matShadeScar = Made("SHADE_SCAR");
            matShadeSight = Made("SHADE_SIGHT", 3900);
            matShadeOwn = Made("SHADE_SEEN", 3901);   // himself, under the others: he never hides a foe
            matShadeSeen = Made("SHADE_SEEN", 3902);
            matShadeUnder = Made("SHADE_UNDER", 3903);
            meshShadeCut = ShadeCutMesh();
            return true;
        }

        void WarmShade(System.Action<Material, Mesh> pair)
        {
            if (!ShadeReady()) return;
            foreach (var m in new[] { matShadePool, matShadeShadow, matShadeSpot, matShadeRibbon, matShadeScar, matShadeSight, matShadeUnder, matShadeSeen, matShadeOwn }) pair(m, kit.meshQuad);
            pair(matShadeCut, meshShadeCut);
        }

        void DestroyShadeParts()
        {
            foreach (var m in new[] { matShadePool, matShadeShadow, matShadeSpot, matShadeRibbon, matShadeCut, matShadeScar, matShadeSight, matShadeOwn, matShadeSeen, matShadeUnder }) if (m != null) Destroy(m);
            if (meshShadeCut != null) Destroy(meshShadeCut);
        }

        /// <summary>A cut round him: most of a circle lying level, 1 m out at its edge (uv.x along it, uv.y 0 inside .. 1 at the edge).</summary>
        static Mesh ShadeCutMesh()
        {
            const int Round = 72, Out = 4;
            const float Turn = 312f;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= Round; i++)
            {
                float u = i / (float)Round, a = (Turn * u - 90f) * Mathf.Deg2Rad;
                for (int j = 0; j <= Out; j++)
                {
                    float r = Mathf.Lerp(0.42f, 1.02f, j / (float)Out);
                    v.Add(new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r));
                    uv.Add(new Vector2(u, j / (float)Out));
                    if (i == Round || j == Out) continue;
                    int k = i * (Out + 1) + j;
                    t.AddRange(new[] { k, k + 1, k + Out + 1, k + Out + 1, k + 1, k + Out + 2 });
                }
            }
            var m = new Mesh { name = "Bishop's shade (cut)", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A strip of shadow along its points, turned to the eye.</summary>
        sealed class ShadeRibbon
        {
            public const int Points = 18;
            public readonly Vector3[] p = new Vector3[Points];
            public readonly KeepLight light;
            readonly Mesh mesh;
            readonly Vector3[] v = new Vector3[Points * 2];

            public ShadeRibbon(Kit kit, Material material)
            {
                mesh = new Mesh { name = "Bishop shade (ribbon)", hideFlags = HideFlags.HideAndDontSave };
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
                light = new KeepLight(kit, material, mesh, "Bishop shade (ribbon)");
            }

            /// <summary>Its points (<see cref="p"/>) have moved: <paramref name="wide"/> m to either side at its middle.</summary>
            public void Lay(float wide, Vector3 eye)
            {
                if (light.t == null) return;
                light.t.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                for (int i = 0; i < Points; i++)
                {
                    Vector3 way = p[Mathf.Min(i + 1, Points - 1)] - p[Mathf.Max(i - 1, 0)], across = Vector3.Cross(way, eye - p[i]);
                    across = across.sqrMagnitude > 1e-8f ? across.normalized : Vector3.right;
                    float w = wide * (0.45f + 0.55f * Mathf.Sin(Mathf.PI * i / (Points - 1f)));
                    v[i * 2] = p[i] - across * w;
                    v[i * 2 + 1] = p[i] + across * w;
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

        /// <summary>A bit of the board (or a black flake) of the burst.</summary>
        sealed class ShadeBit
        {
            public Kit.Prop prop;
            public Vector3 at, way, size, speed, axis;
            public float dist, tilt, yaw, lift, spin, turned;
        }

        /// <summary>Someone seen through the board: a copy of the body as it stands this frame.</summary>
        sealed class ShadeSeen
        {
            public SwordFightSkills who;
            public Mesh mesh;
            public KeepLight body, mark;
            public bool now;
            public float inside;

            public void Destroy()
            {
                body.Destroy();
                mark.Destroy();
                if (mesh != null) Object.Destroy(mesh);
            }
        }

        static float ShadeEase(float from, float to, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, x));
        /// <summary>A clock of the picture's own: on by the frame, never far from the skill's, never back.</summary>
        static float ShadeClock(float was, float now, float d) => was < 0f ? now : Mathf.Max(was, Mathf.Clamp(was + d, now, now + 0.03f));

        void ShadeShow(KeepLight l, float alpha, Kit.Palette pal, float clock) =>
            l.Show(alpha, KeepTimes(pal.main, 1.1f), KeepTimes(Color.Lerp(pal.light, Color.white, 0.3f), 1.5f), ShadeDeep, clock);

        /// <summary>The dark of it: the obsidian of his X's bars (SwordFightSkillFx.Bishop.cs), a little deeper.</summary>
        static readonly Color ShadeDeep = new Color(0.013f, 0.013f, 0.017f, 1f);

        /// <summary>A quad of the shader level at <paramref name="at"/>, its +y along <paramref name="along"/>.</summary>
        static void ShadeLay(KeepLight l, Vector3 at, Vector3 along, float halfWide, float halfLong)
        {
            if (l.t == null) return;
            l.t.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.up, along));
            l.t.localScale = new Vector3(2f * halfWide, 2f * halfLong, 1f);
        }

        Kit.Fx MakeShadeBishop(SwordFightSkills s)
        {
            var T = SwordFightSkills.Third;
            var pool = new KeepLight(kit, matShadePool, kit.meshQuad, "Bishop shade (pool)");
            var mouth = new KeepLight(kit, matShadePool, kit.meshQuad, "Bishop shade (mouth)");
            var shadow = new KeepLight(kit, matShadeShadow, kit.meshQuad, "Bishop shade (shadow)");
            var spot = new KeepLight(kit, matShadeSpot, kit.meshQuad, "Bishop shade (spot)");
            var scar = new KeepLight(kit, matShadeScar, kit.meshQuad, "Bishop shade (scar)");
            var cuts = new[] { new KeepLight(kit, matShadeCut, meshShadeCut, "Bishop shade (cut)"), new KeepLight(kit, matShadeCut, meshShadeCut, "Bishop shade (cut)") };
            var ribbons = new ShadeRibbon[9];
            for (int i = 0; i < ribbons.Length; i++) ribbons[i] = new ShadeRibbon(kit, matShadeRibbon);
            var boards = new List<ShadeBit>();
            var flakes = new List<ShadeBit>();
            // His own player's screen only: made when it is first needed.
            KeepLight sight = null, reach = null;
            SwordFightArena arena = null;
            var seen = new List<ShadeSeen>();

            Vector4 room = new Vector4(-1e4f, -1e4f, 1e4f, 1e4f);
            var board = SwordFightEdgeFloor.Current;
            if (board != null && board.Find()) room = new Vector4(board.Area.xMin, board.Area.yMin, board.Area.xMax, board.Area.yMax);
            foreach (var l in new[] { pool, mouth, shadow, spot, scar }) l.block.SetVector(KeepRoomId, room);

            // Seconds since: it began, he went under, the spot was fixed, he came up, it was let go of before he did (-1: not yet).
            float down = -1f, under = -1f, locked = -1f, up = -1f, off = -1f, ink = 0f, shown = 0f;
            Vector3 feet = Kit.FloorUnder(s.Pawn.Hips.position, 1.5f), at = feet, along = Kit.FlatDir(s.ThirdDir, Vector3.forward);

            var fx = new Kit.Fx();
            fx.step = (x, d) =>
            {
                bool held = off < 0f && kit.Held(x) && s != null && s.Pawn != null && s.ThirdStage != SfThird.None;
                float upWas = up;
                if (under >= 0f) under += d;
                if (held)
                {
                    float now = s.ThirdTime;
                    if (s.ThirdStage == SfThird.Windup)
                    {
                        down = ShadeClock(down, now, d);
                        if (now < T.bishopDive * T.bishopOpen) at = feet = Kit.FloorUnder(s.Pawn.Hips.position, 1.5f);   // (then he is on his way down)
                    }
                    else if (s.ThirdStage == SfThird.Active)
                    {
                        down = Mathf.Max(down, T.bishopDive);
                        if (under < 0f) { under = now; at = s.ThirdAt; }
                        bool isLocked = s.ThirdDetail == SwordFightSkills.ThirdLockText;
                        if (isLocked) locked = ShadeClock(locked, now, d);
                        // (Between two of the host's packets a client's shadow runs on at its speed.)
                        Vector3 to = s.ThirdAt;
                        at = isLocked || Vector3.Distance(at, to) > 3f ? to : Vector3.MoveTowards(at, to, T.bishopSpeed * 1.3f * d);
                    }
                    else if (s.ThirdDetail == SwordFightSkills.ThirdRiseText) { up = ShadeClock(up, now, d); at = s.ThirdAt; }
                    else up = Mathf.Max(0f, up) + d;
                    if (up < 0f) along = Vector3.Slerp(along, Kit.FlatDir(s.ThirdDir, along), 1f - Mathf.Exp(-14f * d));
                }
                else if (up >= 0f) up += d;
                else off = Mathf.Max(0f, off) + d;
                if (up > 2.7f || off > 0.5f) return false;
                // Down again: his weight on the boards.
                if (held && upWas >= 0f && upWas < T.bishopAir && up >= T.bishopAir)
                {
                    DustSpread(at, 9, 0.85f, 0.2f, FloorWood(at));
                    Shake(s.Pawn, null, 0.07f, 7);
                }

                var pal = PieceColors(PieceKind.Bishop);
                Vector3 eye = Eye, side = Vector3.Cross(Vector3.up, along);
                float clock = x.age + 5f, left = off < 0f ? 1f : 1f - Mathf.Clamp01(off / 0.25f);
                float open = T.bishopDive * T.bishopOpen;

                // The hole he goes down into; it shuts over him.
                float hole = Kit.EaseOutBack(down / Mathf.Max(0.05f, T.bishopDive * 0.5f)) * (under < 0f ? 1f : 1f - ShadeEase(0.02f, 0.32f, under)) * left;
                ShadeLay(pool, feet + Vector3.up * ThirdLift, along, 1.2f, 1.2f);
                pool.block.SetFloat(ThirdFillId, Mathf.Clamp01(hole));
                ShadeShow(pool, hole > 0.02f && down >= 0f ? 1f : 0f, pal, clock);

                // His shadow over the boards.
                bool gliding = under >= 0f && locked < 0f && up < 0f && off < 0f;
                shown = Mathf.MoveTowards(shown, gliding ? 1f : 0f, d * (gliding ? 5f : 9f));
                ShadeLay(shadow, at + Vector3.up * ThirdLift, along, 0.85f, 1.35f);
                ShadeShow(shadow, shown, pal, clock);

                // The spot: his true reach from the first frame, everything in it getting ready.
                float set = locked < 0f ? 0f : Mathf.Clamp01(locked / Mathf.Max(0.05f, T.bishopLock));
                float wide = T.bishopRadius / ShadeReach;
                ShadeLay(spot, at + Vector3.up * (ThirdLift + 0.008f), along, wide, wide);
                spot.block.SetFloat(ThirdFillId, up >= 0f ? 1f : set);
                spot.block.SetFloat(ThirdReachId, ShadeReach);
                ShadeShow(spot, locked < 0f ? 0f : (up < 0f ? Mathf.Clamp01(locked / 0.05f) : 1f - Mathf.Clamp01(up / 0.10f)) * left, pal, clock);
                if (locked >= 0f && boards.Count == 0) ShadeHeave(boards, x, at);
                StepShadeBoards(boards, set, up, off, d);

                // Up through it.
                float gape = up < 0f ? 0f : Mathf.Min(1f, 0.55f + up / 0.1f) * (1f - ShadeEase(0.26f, 0.62f, up));
                ShadeLay(mouth, at + Vector3.up * (ThirdLift + 0.004f), along, 1.35f, 1.35f);
                mouth.block.SetFloat(ThirdFillId, gape);
                ShadeShow(mouth, gape > 0.02f ? 1f : 0f, pal, clock);
                for (int i = 0; i < 2; i++)
                {
                    // Two cuts round him, tipped across one another: an X from before him and from behind, out to where the blow reaches.
                    float since = up - 0.05f - 0.08f * i;
                    cuts[i].t.SetPositionAndRotation(at + Vector3.up * 1.02f, Quaternion.LookRotation(along) * Quaternion.Euler(0f, 0f, i == 0 ? 39f : -39f));
                    cuts[i].t.localScale = new Vector3(i == 0 ? -1f : 1f, 1f, 1f) * T.bishopRadius;
                    cuts[i].block.SetFloat(KeepFrontId, Kit.EaseOut(since / 0.17f) * 1.02f);
                    cuts[i].block.SetFloat(KeepBackId, ShadeEase(0.10f, 0.46f, since) * 1.25f);
                    ShadeShow(cuts[i], since > 0f && since < 0.48f ? 1f : 0f, pal, clock);
                }
                ShadeLay(scar, at + Vector3.up * 0.021f, along, wide, wide);
                scar.block.SetFloat(ThirdFillId, Kit.EaseOut((up - 0.04f) / 0.14f));
                scar.block.SetFloat(ThirdReachId, ShadeReach * 0.96f);
                scar.block.SetFloat(KeepHeatId, Mathf.Exp(-Mathf.Max(0f, up - 0.1f) / 0.38f));
                ShadeShow(scar, up < 0.04f ? 0f : 1f - ShadeEase(1.5f, 2.6f, up), pal, clock);
                if (up >= 0f && flakes.Count == 0) ShadeShed(flakes, x, at);
                StepShadeFlakes(flakes, up, d);

                for (int i = 0; i < ribbons.Length; i++) ShadeWind(ribbons[i], i, down, under, locked, up, open, T, at, feet, along, side, eye, clock, left, pal);

                // His own player's screen.
                bool mine = s != null && s.Pawn != null && s.Pawn == Viewer && (ViewOverride == null || ShadeThroughFilm);
                // The dark over it: how far the two cuts are drawn, how far its pieces have gone apart (1: none of it).
                float power = 0f, cut = 1f, apart = 1f;
                if (up >= 0f) { ink = 0f; cut = up / 0.05f; apart = ShadeEase(0.04f, 0.26f, up); }
                else if (off >= 0f) ink = Mathf.MoveTowards(ink, 0f, d * 6f);
                else if (locked >= 0f) { power = 1f; ink = ShadeEase(T.bishopLock - 0.14f, T.bishopLock - 0.03f, locked); }
                else if (under >= 0f) { power = 1f; ink = 0f; cut = (under - 0.02f) / 0.16f; apart = ShadeEase(0.16f, 0.50f, under); }
                else ink = ShadeEase(open + 0.02f, T.bishopDive - 0.03f, down);
                bool worn = mine && (power > 0f || ink > 0.002f || apart < 0.999f);
                var cam = ViewCamera;
                if (worn && cam != null)
                {
                    if (sight == null)
                    {
                        sight = new KeepLight(kit, matShadeSight, kit.meshQuad, "Bishop shade (sight)");
                        arena = FindFirstObjectByType<SwordFightArena>();
                        reach = new KeepLight(kit, matShadeUnder, kit.meshQuad, "Bishop shade (reach)");
                    }
                    // Hung on the camera, so nothing that moves the camera after this leaves it behind.
                    if (sight.t.parent != cam.transform) sight.t.SetParent(cam.transform, false);
                    float near = cam.nearClipPlane + 0.02f, tall = 2f * near * Mathf.Tan(Mathf.Min(140f, cam.fieldOfView + 20f) * 0.5f * Mathf.Deg2Rad);
                    sight.t.localPosition = Vector3.forward * near;
                    sight.t.localRotation = Quaternion.identity;
                    sight.t.localScale = new Vector3(tall * Mathf.Max(cam.aspect, 16f / 9f) * 1.1f, tall, 1f);
                    sight.block.SetFloat(ShadePowerId, power);
                    sight.block.SetFloat(ShadeInkId, ink);
                    sight.block.SetFloat(KeepFrontId, Mathf.Clamp01(cut));
                    sight.block.SetFloat(KeepBackId, apart);
                    // The swords come in as the dark goes, and close a little for the strike.
                    float close = power > 0f ? Mathf.Lerp(-2.6f, 0f, apart) + set * set : 0f;
                    sight.block.SetFloat(ShadeCloseId, close);
                    // The board's own squares (it lies round the world's origin): light and dark ones show from below too.
                    float square = 0f;
                    if (arena != null) arena.SquareAt(at, out _, out square);
                    sight.block.SetVector(ShadeBoardId, new Vector4(SwordBoard.Size * 0.5f, Mathf.Max(square, 0.01f), at.y - BoardThick, square > 0.1f ? 1f : 0f));
                    ShadeShow(sight, 1f, pal, clock);
                    float lit = power > 0f ? Mathf.InverseLerp(0.35f, 0.9f, apart) * (1f - ink) : 0f;
                    float floor = at.y - BoardThick - 0.02f;
                    ShadeLay(reach, new Vector3(at.x, floor, at.z), along, wide, wide);
                    reach.block.SetFloat(ThirdKindId, 0f);
                    reach.block.SetFloat(ThirdReachId, ShadeReach);
                    reach.block.SetFloat(ThirdFillId, set);
                    reach.block.SetFloat(ShadeCloseId, close);
                    reach.block.SetFloat(ShadeLeftId, locked >= 0f ? 0f : 1f - Mathf.Clamp01(under / Mathf.Max(0.1f, T.bishopUnder)));
                    ShadeShow(reach, lit, pal, clock);
                    StepShadeSeen(seen, s, at, floor, lit, close, d, pal, clock);
                }
                else if (sight != null)
                {
                    ShadeShow(sight, 0f, pal, clock);
                    ShadeShow(reach, 0f, pal, clock);
                    StepShadeSeen(seen, s, at, 0f, 0f, 0f, d, pal, clock);
                }
                return true;
            };
            fx.end = () =>
            {
                foreach (var l in new[] { pool, mouth, shadow, spot, scar, cuts[0], cuts[1], sight, reach }) l?.Destroy();
                foreach (var r in ribbons) r.Destroy();
                foreach (var o in seen) o.Destroy();
            };
            return fx;
        }

        /// <summary>One strand of shadow: winding up round him as the hole opens and drawn down after him, standing up out of the
        /// spot, thrown up round him as he comes out.</summary>
        void ShadeWind(ShadeRibbon r, int i, float down, float under, float locked, float up, float open, SwordFightThirdParams T, Vector3 at, Vector3 feet, Vector3 along, Vector3 side, Vector3 eye, float clock, float left, Kit.Palette pal)
        {
            float own = i * 137.5f * Mathf.Deg2Rad, vary = Mathf.Repeat(i * 0.618f, 1f), alpha, eaten, wide;
            Vector3 foot;
            float tall, near, far, wind, turn;
            if (up >= 0f)
            {
                foot = at;
                tall = (2.5f + 1.3f * vary) * Kit.EaseOut(up / 0.20f); near = 0.62f; far = 0.24f + 0.5f * vary; wind = 3.6f + 1.6f * vary; turn = up * 7.5f;
                eaten = ShadeEase(0.14f, 0.78f, up) * 1.15f; alpha = up < 0.82f ? 1f : 0f; wide = 0.15f + 0.05f * vary;
            }
            else if (locked >= 0f)
            {
                float u = Mathf.Clamp01(locked / Mathf.Max(0.05f, T.bishopLock));
                foot = at;
                tall = (0.35f + 0.75f * vary) * u * u; near = Mathf.Lerp(1.15f, 0.7f, u); far = near * 0.55f; wind = 1.2f; turn = locked * (2f + 5f * u);
                eaten = 0.12f; alpha = Mathf.Clamp01(locked / 0.15f); wide = 0.055f + 0.02f * vary;
            }
            else
            {
                float sinks = Mathf.InverseLerp(open, T.bishopDive, down);
                foot = feet;
                tall = (1.1f + 0.75f * vary) * Kit.EaseOut(down / 0.24f) * (1f - sinks * sinks); near = Mathf.Lerp(0.92f, 0.5f, sinks); far = 0.36f + 0.2f * vary; wind = 2.4f; turn = down * 6.5f;
                eaten = under < 0f ? 0.05f : ShadeEase(0f, 0.2f, under) * 1.2f; alpha = under < 0.2f ? Mathf.Clamp01(down / 0.08f) : 0f; wide = 0.10f + 0.03f * vary;
            }
            alpha *= left;
            if (alpha > 0.004f && tall > 0.02f)
            {
                for (int k = 0; k < ShadeRibbon.Points; k++)
                {
                    float u = k / (ShadeRibbon.Points - 1f), a = own + wind * u + turn;
                    float out_ = Mathf.Lerp(near, far, Mathf.Sqrt(u)) + 0.05f * Mathf.Sin(clock * 9f + u * 8f + i);
                    r.p[k] = foot + (along * Mathf.Cos(a) + side * Mathf.Sin(a)) * out_ + Vector3.up * (0.02f + tall * u);
                }
                r.Lay(wide, eye);
            }
            else alpha = 0f;
            r.light.block.SetFloat(KeepBackId, eaten);
            ShadeShow(r.light, alpha, pal, clock);
        }

        // ---------------------------------------------------------------- the boards he breaks, the flakes

        /// <summary>The boards over the spot, still lying where they are.</summary>
        void ShadeHeave(List<ShadeBit> bits, Kit.Fx x, Vector3 spot)
        {
            for (int i = 0; i < 18; i++)
            {
                float a = i * 137.5f + Random.Range(-14f, 14f), dist = Mathf.Lerp(0.18f, 1.2f, Mathf.Sqrt((i + 0.5f) / 18f)) * Random.Range(0.92f, 1.08f);
                Vector3 way = Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward, at = spot + way * dist;
                if (!OnBoard(at)) continue;
                float near = 1f - dist / 1.35f;
                var b = new ShadeBit
                {
                    at = at, way = way, dist = dist, yaw = Random.Range(-40f, 40f), tilt = Random.Range(12f, 26f) * (0.6f + near), lift = 0.05f + 0.09f * near,
                    size = new Vector3(Random.Range(0.10f, 0.22f), Random.Range(0.028f, 0.05f), Random.Range(0.14f, 0.32f)), axis = Random.onUnitSphere, spin = Random.Range(300f, 900f),
                    speed = way * Random.Range(1.6f, 4.2f) + Vector3.up * Mathf.Lerp(3.4f, 8.2f, near) * Random.Range(0.8f, 1.15f),
                };
                b.prop = new Kit.Prop(kit, kit.RoundBox(new Vector3(1f, 0.16f, 1.4f), 0.03f), ChipsOf(FloorWood(at), Random.Range(0.75f, 1f)), "Bishop shade (board)", null, ChipMaterial()) { inkWidth = 0f };
                b.prop.Show(false);
                bits.Add(b);
                x.props.Add(b.prop);
            }
        }

        void StepShadeBoards(List<ShadeBit> bits, float set, float up, float off, float d)
        {
            foreach (var b in bits)
            {
                float size = 1f, rises = Kit.EaseOut(set * 1.6f - b.dist * 0.5f);
                Quaternion turn = Quaternion.LookRotation(b.way) * Quaternion.Euler(0f, b.yaw, 0f) * Quaternion.Euler(-b.tilt * rises, 0f, 0f);
                Vector3 at = b.at + Vector3.up * (b.lift * rises - b.size.y * 0.7f * (1f - rises));
                if (up < 0f) at += Vector3.up * (0.014f * set * Mathf.Sin(b.turned += d * 70f));   // shaking harder and harder
                else
                {
                    if (b.lift > 0f) { b.at = at; b.lift = -1f; b.turned = 0f; }   // let go
                    b.speed += Physics.gravity * d;
                    b.at += b.speed * d;
                    b.turned += b.spin * d;
                    at = b.at;
                    turn = Quaternion.AngleAxis(b.turned, b.axis) * Quaternion.LookRotation(b.way);
                    size = 1f - ShadeEase(0.8f, 1.3f, up);
                }
                if (off >= 0f) size = 1f - Mathf.Clamp01(off / 0.3f);
                bool on = size > 0.02f && (rises > 0f || up >= 0f);
                b.prop.Show(on);
                if (!on) continue;
                b.prop.t.SetPositionAndRotation(at, turn);
                b.prop.t.localScale = b.size * size;
                b.prop.Apply();
            }
        }

        /// <summary>Splinters of silver thrown up with him, coming down slowly after.</summary>
        void ShadeShed(List<ShadeBit> bits, Kit.Fx x, Vector3 spot)
        {
            for (int i = 0; i < 20; i++)
            {
                float a = i * 137.5f * Mathf.Deg2Rad;
                Vector3 way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var b = new ShadeBit
                {
                    at = spot + way * Random.Range(0.1f, 0.5f) + Vector3.up * 0.1f, way = way, axis = Random.onUnitSphere, spin = Random.Range(120f, 420f),
                    size = new Vector3(Random.Range(0.03f, 0.055f), 0.006f, Random.Range(0.09f, 0.17f)), speed = way * Random.Range(0.8f, 2.4f) + Vector3.up * Random.Range(6f, 11.5f), dist = Random.Range(0f, 6f), lift = Random.Range(1.5f, 2.4f),
                };
                b.prop = new Kit.Prop(kit, kit.RoundBox(new Vector3(1f, 0.2f, 1f), 0.05f), ChipsOf(PieceColors(PieceKind.Bishop).main, Random.Range(0.8f, 1f)), "Bishop shade (flake)", null, ChipMaterial()) { inkWidth = 0f };
                b.prop.Show(false);
                bits.Add(b);
                x.props.Add(b.prop);
            }
        }

        void StepShadeFlakes(List<ShadeBit> bits, float up, float d)
        {
            foreach (var b in bits)
            {
                // Light things: the air stops them at once, then they sway down.
                b.speed = Vector3.Lerp(b.speed, new Vector3(Mathf.Sin(up * 4f + b.dist) * 0.5f, -0.75f, Mathf.Cos(up * 3.3f + b.dist) * 0.5f), 1f - Mathf.Exp(-6.5f * d));
                b.at += b.speed * d;
                b.turned += b.spin * d;
                float size = 1f - ShadeEase(b.lift - 0.4f, b.lift, up);
                b.prop.Show(size > 0.02f);
                if (size <= 0.02f) continue;
                b.prop.t.SetPositionAndRotation(b.at, Quaternion.AngleAxis(b.turned, b.axis));
                b.prop.t.localScale = b.size * size;
                b.prop.Apply();
            }
        }

        // ---------------------------------------------------------------- the others, through the board

        /// <summary>The others as he sees them from below: a copy of each body as it is this frame, and for a foe the square under
        /// its feet, filled once it stands where the burst reaches (the same test as the blow's: its hips, flat).</summary>
        void StepShadeSeen(List<ShadeSeen> seen, SwordFightSkills s, Vector3 at, float under, float lit, float close, float d, Kit.Palette pal, float clock)
        {
            foreach (var o in seen) o.now = false;
            if (lit > 0.004f)
                foreach (var other in SwordFightSkills.All)
                {
                    if (other == null || other.Pawn == null || other.Fighter == null || !other.Fighter.Alive) continue;
                    bool own = other == s;   // (himself too: dark on the dark board, how he swims was not to be seen)
                    if (!own && (other.Submerged || other.Pawn.Hips.position.y < at.y - 0.4f)) continue;   // off the board
                    ShadeSeen o = null;
                    foreach (var have in seen) if (have.who == other) o = have;
                    if (o == null)
                    {
                        o = new ShadeSeen { who = other, mesh = new Mesh { name = "Bishop shade (seen)", hideFlags = HideFlags.HideAndDontSave } };
                        o.mesh.MarkDynamic();
                        o.body = new KeepLight(kit, own ? matShadeOwn : matShadeSeen, o.mesh, "Bishop shade (seen)");
                        o.mark = new KeepLight(kit, matShadeUnder, kit.meshQuad, "Bishop shade (feet)");
                        seen.Add(o);
                    }
                    var skin = DrawnSkin(other.Pawn);
                    if (skin == null) continue;
                    o.now = true;
                    skin.BakeMesh(o.mesh, true);
                    o.body.t.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
                    o.body.t.localScale = skin.transform.lossyScale;   // the bake leaves the renderer's own scale out (the pieces' is 100)
                    bool foe = other.Pawn.Team != s.Pawn.Team;
                    Vector3 hips = other.Pawn.Hips.position, off = hips - at;
                    off.y = 0f;
                    o.inside = Mathf.MoveTowards(o.inside, foe && other.Fighter.Protection <= 0f && off.magnitude <= SwordFightSkills.Third.bishopRadius ? 1f : 0f, d * 12f);
                    o.body.block.SetFloat(ThirdKindId, own ? 2f : foe ? 0f : 1f);
                    o.body.block.SetFloat(ThirdFillId, o.inside);
                    o.body.block.SetFloat(ShadeCloseId, close);
                    o.mark.block.SetFloat(ShadeCloseId, close);
                    ShadeShow(o.body, lit, pal, clock);
                    ShadeLay(o.mark, new Vector3(hips.x, under, hips.z), Vector3.forward, 0.75f, 0.75f);
                    o.mark.block.SetFloat(ThirdKindId, 1f);
                    o.mark.block.SetFloat(ThirdFillId, o.inside);
                    ShadeShow(o.mark, foe ? lit : 0f, pal, clock);
                }
            foreach (var o in seen)
                if (!o.now) { ShadeShow(o.body, 0f, pal, clock); ShadeShow(o.mark, 0f, pal, clock); }
        }

        // ---------------------------------------------------------------- the moments (OnThirdPieceFx)

        /// <summary>He comes up through the floor: the weight of it.</summary>
        void BishopShadeRiseFx(SfFxEvent e)
        {
            var pal = PieceColors(PieceKind.Bishop);
            // 2026-12-31 (the user: "올라 올 때 좀 더 풍 하고"): the air comes up with him - a low sheet of dust driven out all round, and a
            // column of it up the way he went.
            DustSpread(e.at, 18, e.size * 1.5f, 0.30f, FloorWood(e.at));
            ShadeColumn(e.at, FloorWood(e.at));
            StoneGrit(e.at + Vector3.up * 0.1f, Vector3.up, 24, 6.8f, FloorWood(e.at));
            SparkLight(e.at + Vector3.up * 1.3f, 2.2f, 0.2f, 4.5f, pal.main);
            if (e.by.Pawn == null) return;
            // The air driven out along his four diagonals, low: thrown up it bent him himself, two heads for a moment.
            for (int i = 0; i < 4; i++)
            {
                Vector3 way = Quaternion.AngleAxis(45f + 90f * i, Vector3.up) * Vector3.forward;
                Air.Kick(e.at + way * 0.75f + Vector3.up * 0.15f, way + Vector3.up * 0.1f, 1.1f, null, 0.05f, 1.7f, 1.3f);
            }
            Shake(e.by.Pawn, null, 0.24f, 14);
            Punch(e.by.Pawn, null, 8f, 17);
            LensShock(e.by.Pawn, null, 0.5f, 0.26f);
        }

        /// <summary>The dust drawn up after him: thick and quick at the foot, thin where he hangs, slow to go.</summary>
        void ShadeColumn(Vector3 at, Color wood)
        {
            var dust = jetDust;
            if (dust == null || !dust.Ready) return;
            SkillDust.Tint(Color.Lerp(wood, Color.white, 0.4f), wood * 0.45f, out var lit, out var shade, 0.2f);
            for (int i = 0; i < 14; i++)
            {
                float a = i * 137.5f * Mathf.Deg2Rad, high = (i + 0.5f) / 14f;
                var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                dust.Emit(at + way * Random.Range(0.08f, 0.3f) + Vector3.up * 0.1f, Vector3.up * Mathf.Lerp(2.5f, 9.5f, high) + way * Mathf.Lerp(1.8f, 0.5f, high),
                          Mathf.Lerp(0.30f, 0.16f, high), Random.Range(0.6f, 0.95f), lit, shade, Random.Range(1.7f, 2.2f), Random.Range(0f, 0.05f), Mathf.Lerp(0.36f, 0.22f, high), at.y);
            }
        }

        /// <summary>The spot is fixed: the boards jump once.</summary>
        void BishopShadeLockFx(SfFxEvent e)
        {
            StoneGrit(e.at + Vector3.up * 0.05f, Vector3.up, 6, 2.2f, FloorWood(e.at));
            Shake(e.by.Pawn, null, 0.04f, 5);
        }
    }
}
