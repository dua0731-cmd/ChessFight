using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
using Kit = ChessFight.RagdollLab.SkillInkKit;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R236, the bishop's diagonal slide drawn (대각선 미끄럼, SwordFightSkills.Edge.cs; 승규 님 10-29: "비숍이 서 있는 자리부터
    /// 색칠된 대각선이 보이고", then "칠하는 범위는 대각선 2칸. 색은 비숍의 고유 색으로"): in his own silver (#C2C9D3, the
    /// board look's BSilver), lying on the board.
    /// - While he picks (E, then a left click goes; E again or a right click calls it off; its owner's screen): every diagonal that goes anywhere from his square: a soft
    ///   light on its squares and a frame round the one it ends on; the one nearest where the camera looks bold, with a line
    ///   to it from the corner of his own square (framed too), the others a thin frame. Turning the mouse moves the bold one
    ///   (the owner's own camera, online too).
    ///   2026-12-31 (user, the slide from anywhere on the board: "시각적으로 어색해진 부분이 있어 이 부분 다듬어줘"): until then each point
    ///   of a frame and a line lay on what was under it, so at the board's edge they climbed the rail; four thin lines ran
    ///   from the middle of his square whatever he aimed at. Now the marks are flat and end before a rail (SlideWood).
    /// - Once he goes (every screen): the way he slides, bold, each square going out as he passes it, gone as he stops.
    /// The slide's own effects are not made yet; its sounds are SwordFightSkillSfx's (BishopSlide*).
    /// </summary>
    public partial class SwordFightSkillFx
    {
        static readonly Color SlideSilver = Kit.Hex("#C2C9D3");
        /// <summary>The most squares drawn on one diagonal (the skill's own number is 2).</summary>
        const int SlideSquares = 4;

        Material slideSquareMat;
        Texture2D slideSquareTex;

        void BishopSlideMarks(SwordFightSkills s, bool mine)
        {
            if (s.EdgeStage == SfEdge.Aim) { if (mine) BishopWaysAim(s); return; }
            if (s.EdgeStage != SfEdge.None) BishopWayGone(s);
        }

        /// <summary>Its diagonals while he picks: the bold one and the faint ones.</summary>
        void BishopWaysAim(SwordFightSkills s)
        {
            var owner = s;
            kit.Keep(s, "bishop slide aim", () =>
            {
                var fx = new Kit.Fx();
                int n = SwordFightSkills.BishopDiagonals.Length;
                // A way: the frame of the square it ends on, and its line. Last, the frame of his own square.
                for (int i = 0; i < n * 2 + 1; i++) fx.strips.Add(LineStrip());
                var pools = new GameObject[n * SlideSquares];
                var blocks = new MaterialPropertyBlock[pools.Length];
                for (int i = 0; i < pools.Length; i++) { pools[i] = SlidePool(); blocks[i] = new MaterialPropertyBlock(); }
                var woods = new SlideWood[pools.Length + 1];
                // 10-29: the aim's own sounds, on his screen like the squares: it opens, and it ends without a slide
                // (E again, a right click, knocked over).
                SwordFightSkillSfx.Moment("BishopSlideAim", owner.Pawn.Hips.position, owner);
                fx.end = () =>
                {
                    foreach (var g in pools) if (g != null) Destroy(g);
                    if (owner != null && owner.Pawn != null && owner.EdgeStage == SfEdge.None)
                        SwordFightSkillSfx.Moment("BishopSlideCancel", owner.Pawn.Hips.position, owner);
                };
                var ways = new int[n];
                var chosen = new float[n];
                var pts = new List<Vector3>();
                fx.step = (x, d) =>
                {
                    if (owner == null || owner.Pawn == null || !kit.Held(x)) return false;
                    int pick = owner.BishopWays(out Vector3 square, out float cell, ways);
                    float grow = Kit.EaseOut(x.age / 0.12f), breathe = 0.86f + 0.14f * Mathf.Sin(kit.Clock * 6f);
                    var home = WoodAt(ref woods[pools.Length], square, cell, x.age);
                    SlideFrame(x.strips[n * 2], pts, home, grow * (pick >= 0 ? 0.45f : 0f), 0.03f);
                    for (int i = 0; i < n; i++)
                    {
                        // The bold one passes to the next over a few frames as the mouse turns.
                        chosen[i] = Mathf.MoveTowards(chosen[i], i == pick ? 1f : 0f, x.age <= d ? 1f : d / 0.09f);
                        float bold = chosen[i];
                        var diag = SwordFightSkills.BishopDiagonals[i];
                        Vector3 step = new Vector3(diag.x, 0f, diag.y) * cell;
                        int count = Mathf.Min(ways[i], SlideSquares);
                        x.strips[i * 2].Hide();
                        for (int k = 0; k < SlideSquares; k++)
                        {
                            int p = i * SlideSquares + k;
                            if (k >= count) { pools[p].SetActive(false); continue; }
                            var wood = WoodAt(ref woods[p], square + step * (k + 1), cell, x.age);
                            bool ends = k == count - 1;
                            SlideLight(pools[p], blocks[p], wood, grow * Mathf.Lerp(ends ? 0.12f : 0.06f, ends ? 0.62f * breathe : 0.3f, bold), bold);
                            if (ends) SlideFrame(x.strips[i * 2], pts, wood, grow * Mathf.Lerp(0.5f, breathe, bold), Mathf.Lerp(0.03f, 0.07f, bold));
                        }
                        SlideLine(x.strips[i * 2 + 1], pts, square, step, home.y, SlideCorner, count - SlideCorner, grow * breathe * bold);
                    }
                    return true;
                };
                return fx;
            });
        }

        /// <summary>The way he slides (every screen): bold, each square going out once he is past its middle; all gone as
        /// he stops.</summary>
        void BishopWayGone(SwordFightSkills s)
        {
            var owner = s;
            kit.Keep(s, "bishop slide way", () =>
            {
                var fx = new Kit.Fx();
                // The frame of the square he goes to, the line to it, the frame of the one he leaves.
                for (int i = 0; i < 3; i++) fx.strips.Add(LineStrip());
                var pools = new GameObject[SlideSquares];
                var blocks = new MaterialPropertyBlock[SlideSquares];
                for (int i = 0; i < SlideSquares; i++) { pools[i] = SlidePool(); blocks[i] = new MaterialPropertyBlock(); }
                var woods = new SlideWood[SlideSquares + 1];
                fx.end = () => { foreach (var g in pools) if (g != null) Destroy(g); };
                var pts = new List<Vector3>();
                fx.step = (x, d) =>
                {
                    if (owner == null || owner.Pawn == null || !kit.Held(x)) return false;
                    var floor = SwordFightEdgeFloor.Current;
                    float cell = floor != null && floor.Snap > 0f ? floor.Snap : 2f;
                    Vector3 from = owner.EdgeAt, way = Kit.FlatDir(owner.EdgeLand - from, owner.EdgeOut);
                    float length = new Vector2(owner.EdgeLand.x - from.x, owner.EdgeLand.z - from.z).magnitude;
                    int count = Mathf.Clamp(Mathf.RoundToInt(length / (cell * 1.41421f)), 0, SlideSquares);
                    Vector3 step = count > 0 ? (owner.EdgeLand - from) / count : Vector3.zero;
                    step.y = 0f;
                    // How far along he is (0 at his square, count at the far one).
                    float along = count > 0 ? Vector3.Dot(owner.Pawn.Hips.position - from, way) / (cell * 1.41421f) : 0f;
                    var X = EdgeS;
                    float fade = owner.EdgeStage == SfEdge.Recovery
                        ? 1f - Mathf.Clamp01(owner.EdgeTime / Mathf.Max(0.05f, X != null ? X.bishopRecovery : 0.25f)) : 1f;
                    var home = WoodAt(ref woods[SlideSquares], from, cell, x.age);
                    SlideFrame(x.strips[2], pts, home, count > 0 ? 0.45f * fade * (1f - Mathf.Clamp01(along / 0.5f)) : 0f, 0.03f);
                    x.strips[0].Hide();
                    for (int k = 0; k < SlideSquares; k++)
                    {
                        if (k >= count) { pools[k].SetActive(false); continue; }
                        // A square goes out once he is past its middle (the last one stays until he stops on it).
                        bool ends = k == count - 1;
                        float a = fade * (ends ? 1f : 1f - Mathf.Clamp01((along - (k + 1)) / 0.5f));
                        var wood = WoodAt(ref woods[k], from + step * (k + 1), cell, x.age);
                        SlideLight(pools[k], blocks[k], wood, a * (ends ? 0.62f : 0.3f), 1f);
                        if (ends) SlideFrame(x.strips[0], pts, wood, a, 0.07f);
                    }
                    // The line is what is still before him.
                    SlideLine(x.strips[1], pts, from, step, home.y, Mathf.Max(SlideCorner, along), count - SlideCorner, fade);
                    return true;
                };
                return fx;
            });
        }

        /// <summary>A square as it is marked: the wood of it one can see, at the floor's height. A rail stands on the outer side
        /// of some squares at the board's edge (SwordFightArena); there the mark ends before it.</summary>
        struct SlideWood
        {
            public Vector3 at;
            public float cell, y, west, east, south, north, until;
        }

        /// <summary>How much of a square its mark takes from the middle to a side, and where its corner is on the diagonal (in squares).</summary>
        const float SlideCorner = 0.45f;

        /// <summary>The square's mark, looked up again when it is another square, and now and then (the board changes).</summary>
        static SlideWood WoodAt(ref SlideWood w, Vector3 at, float cell, float now)
        {
            if (w.cell == cell && now < w.until && (w.at - at).sqrMagnitude < 1e-4f) return w;
            w.at = at;
            w.cell = cell;
            w.until = now + 0.4f;
            w.y = Kit.FloorUnder(at, 1.5f).y;
            w.west = Clear(at, Vector3.left, cell, w.y);
            w.east = Clear(at, Vector3.right, cell, w.y);
            w.south = Clear(at, Vector3.back, cell, w.y);
            w.north = Clear(at, Vector3.forward, cell, w.y);
            return w;
        }

        /// <summary>How far from the square's middle its mark goes on one side: less where something stands on that side.</summary>
        static float Clear(Vector3 at, Vector3 way, float cell, float y)
        {
            Vector3 along = Vector3.Cross(Vector3.up, way) * (cell * 0.35f);
            float whole = cell * SlideCorner, h = whole;
            bool Raised(Vector3 p) => Kit.FloorUnder(p, 1.5f).y > y + 0.03f;
            while (h > cell * 0.25f && (Raised(at + way * h) || Raised(at + way * h + along) || Raised(at + way * h - along))) h -= cell * 0.02f;
            return h < whole ? h - cell * 0.03f : whole;
        }

        /// <summary>The frame round a square: one line, its corners square.</summary>
        void SlideFrame(Kit.Strip frame, List<Vector3> pts, in SlideWood w, float alpha, float width)
        {
            if (alpha <= 0.01f) { frame.Hide(); return; }
            float y = w.y + 0.015f, x0 = w.at.x - w.west, x1 = w.at.x + w.east, z0 = w.at.z - w.south, z1 = w.at.z + w.north, near = width * 1.5f;
            pts.Clear();
            // From the middle of one side round to it again; a point close by on either side of a corner, so that the line turns
            // there at 45 degrees (it is made as much wider: see below).
            pts.Add(new Vector3((x0 + x1) * 0.5f, y, z0));
            void Corner(float x, float z, float inX, float inZ, float outX, float outZ)
            {
                pts.Add(new Vector3(x + inX * near, y, z + inZ * near));
                pts.Add(new Vector3(x, y, z));
                pts.Add(new Vector3(x + outX * near, y, z + outZ * near));
            }
            Corner(x1, z0, -1f, 0f, 0f, 1f);
            Corner(x1, z1, 0f, -1f, -1f, 0f);
            Corner(x0, z1, 1f, 0f, 0f, -1f);
            Corner(x0, z0, 0f, 1f, 1f, 0f);
            pts.Add(pts[0]);
            TintStrip(frame, SlideSilver);
            frame.Build(pts, j => j % 3 == 2 ? width * 1.41421f : width, kit.Eye, true);
            // Its ends meet: no fading out toward them (Skill Band fades the last 4 % before the tail and the head).
            frame.tail = -0.2f;
            frame.head = 1.2f;
            frame.opacity = alpha * 0.95f;
            frame.Apply();
        }

        /// <summary>The soft light on a square's wood.</summary>
        void SlideLight(GameObject pool, MaterialPropertyBlock block, in SlideWood w, float alpha, float bold)
        {
            pool.SetActive(alpha > 0.01f);
            if (alpha <= 0.01f) return;
            pool.transform.SetPositionAndRotation(new Vector3(w.at.x + (w.east - w.west) * 0.5f, w.y + 0.017f, w.at.z + (w.north - w.south) * 0.5f),
                Quaternion.LookRotation(Vector3.down, Vector3.forward));
            pool.transform.localScale = new Vector3(w.east + w.west, w.north + w.south, 1f) * 1.02f;
            Color c = SlideSilver * Mathf.Lerp(0.5f, 0.75f, bold);
            c.a = alpha;
            block.SetColor(LitMaterials.BaseColorId, c);
            pool.GetComponent<MeshRenderer>().SetPropertyBlock(block);
        }

        /// <summary>The line along a diagonal, from <paramref name="start"/> to <paramref name="end"/> (in squares from the middle
        /// of his own): from the corner of his square to the corner of the one he goes to.</summary>
        void SlideLine(Kit.Strip line, List<Vector3> pts, Vector3 square, Vector3 step, float y, float start, float end, float alpha)
        {
            if (alpha <= 0.01f || end - start < 0.02f) { line.Hide(); return; }
            pts.Clear();
            for (int j = 0; j <= 4; j++)
            {
                Vector3 p = square + step * Mathf.Lerp(start, end, j / 4f);
                pts.Add(new Vector3(p.x, y + 0.016f, p.z));
            }
            TintStrip(line, SlideSilver);
            line.Build(pts, j => 0.05f, kit.Eye, true);
            line.opacity = alpha * 0.9f;
            line.Apply();
        }

        /// <summary>A soft square of light lying on the board (added onto the wood).</summary>
        GameObject SlidePool()
        {
            var go = new GameObject("Bishop slide square", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(kit.root, false);
            go.GetComponent<MeshFilter>().sharedMesh = kit.meshQuad;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = SlideSquareMaterial();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
            return go;
        }

        Material SlideSquareMaterial()
        {
            if (slideSquareMat != null) return slideSquareMat;
            slideSquareTex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    // Even inside, soft toward the edges (the outline draws the edge itself).
                    float e = Mathf.Min(Mathf.Min(x, 63 - x), Mathf.Min(y, 63 - y)) / 10f;
                    slideSquareTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e))));
                }
            slideSquareTex.Apply();
            slideSquareMat = new Material(Shader.Find(LitMaterials.ParticlesUnlitName)) { hideFlags = HideFlags.HideAndDontSave, name = "Bishop slide square" };
            LitMaterials.MakeTransparent(slideSquareMat, true);
            slideSquareMat.SetTexture("_BaseMap", slideSquareTex);
            slideSquareMat.SetFloat("_Cull", 0f);
            return slideSquareMat;
        }
    }
}
