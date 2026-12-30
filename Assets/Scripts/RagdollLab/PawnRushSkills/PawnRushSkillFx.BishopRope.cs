using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The bishop's rope drawn (10-26, RagdollPawn.BishopLasso.cs; 승규 님: "소드파이트에서 비숍이 구원의 손 할 때 밧줄 그걸로 … 실사에
    /// 맞게"). The Sword Fight rescue rope's look (SwordFightSkillFx.RopeHand.cs): a real three-strand hemp rope, dark and
    /// weathered so it reads on the light squares and the ivory pieces, built along its curve each frame, falling and lying on
    /// the floor (<see cref="LassoStrand"/>). R1250 (the user 2026-12-30): one rope instead of the X - swung round over the
    /// head in a wide noose and thrown (<see cref="BishopLassoFx"/>); caught, it goes round the pillars, winds round legs and
    /// is tied to stakes (<see cref="RopeFx"/>, a drawing of <see cref="SkillRope"/>).
    /// No lights anywhere (10-26, 승규 님: "불빛도 지워줘").
    /// </summary>
    public partial class PawnRushSkillFx
    {
        /// <summary>The rope's thickness (m): thinner than 6 cm the builder's strand normals fold in (Sword Fight's note).</summary>
        const float LassoThick = 0.06f;
        static readonly Color LassoHemp = new Color(0.42f, 0.3f, 0.17f);
        /// <summary>R996 (Docs/Skills/PAWN_RUSH_SKILL_TEAM_TEXTURES_v0.1.md §4-3, the 교차 밧줄 row): the white team's bleached
        /// hemp; the black team's tarred rope (a satin sheen) with a gold yarn laid along one strand's crown.</summary>
        static readonly Color LassoBleached = new Color(0.86f, 0.81f, 0.71f), LassoTar = new Color(0.27f, 0.23f, 0.21f), LassoGoldYarn = new Color(0.85f, 0.66f, 0.23f);
        Material lassoMat, lassoWhiteMat, lassoBlackMat;
        Texture2D lassoYarn;

        /// <summary>The rope for <paramref name="b"/>'s team, or the weathered natural hemp (no team: the test bed's look).</summary>
        Material LassoMaterial(RagdollPawn b = null)
        {
            if (Dress(b) != null)
            {
                if (b.Team == ChessFight.Gameplay.Teams.Black) return lassoBlackMat != null ? lassoBlackMat : lassoBlackMat = LassoTeamMaterial(true);
                return lassoWhiteMat != null ? lassoWhiteMat : lassoWhiteMat = LassoTeamMaterial(false);
            }
            if (lassoMat != null) return lassoMat;
            lassoMat = LitMaterials.NewLit(LassoHemp, 0.08f);
            lassoMat.hideFlags = HideFlags.HideAndDontSave;
            lassoMat.name = "Bishop hemp rope";
            return lassoMat;
        }

        Material LassoTeamMaterial(bool black)
        {
            Material m;
            if (black)
            {
                // Across the rope's uv (x along it in lays, y once round it, BuildRope) a strand's crown lies where y - x is
                // whole (RopePoint's lobes turn once round per lay): the gold yarn there, tar everywhere else.
                const int N = 64;
                lassoYarn = new Texture2D(N, N, TextureFormat.RGBA32, true)
                {
                    name = "Bishop rope gold yarn", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave,
                };
                var px = new Color[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float d = Mathf.Repeat((y - x) / (float)N + 0.5f, 1f) - 0.5f;   // how far round from the crown (turns)
                        px[y * N + x] = Mathf.Abs(d) < 0.045f ? LassoGoldYarn : LassoTar;
                    }
                lassoYarn.SetPixels(px);
                lassoYarn.Apply(true);
                m = LitMaterials.NewLit(Color.white, 0.32f);
                m.mainTexture = lassoYarn;
            }
            else m = LitMaterials.NewLit(LassoBleached, 0.1f);
            m.hideFlags = HideFlags.HideAndDontSave;
            m.name = black ? "Bishop tarred rope" : "Bishop bleached rope";
            return m;
        }

        /// <summary>The fibres a rope of <paramref name="b"/>'s team sheds (bleached, tarred; the natural hemp's).</summary>
        Color LassoFibre(RagdollPawn b) =>
            Dress(b) == null ? LassoHemp : b.Team == ChessFight.Gameplay.Teams.Black ? LassoTar : LassoBleached * 0.9f;

        void DestroyLasso()
        {
            if (lassoMat != null) Destroy(lassoMat);
            if (lassoWhiteMat != null) Destroy(lassoWhiteMat);
            if (lassoBlackMat != null) Destroy(lassoBlackMat);
            if (lassoYarn != null) Destroy(lassoYarn);
            lassoMat = lassoWhiteMat = lassoBlackMat = null;
            lassoYarn = null;
        }

        GameObject LassoObject(string name, Mesh mesh, RagdollPawn b = null)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(kit.root, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = LassoMaterial(b);
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = false;   // a thin tube speckles black with its own shadow
            return go;
        }

        /// <summary>A rope along world points, built round a pivot a metre to its side (the builder turns its strands from the
        /// mesh's own origin, which must not lie along the rope).</summary>
        static void LassoRun(GameObject go, Mesh mesh, List<Vector3> world, float thick)
        {
            int n = world.Count;
            if (n < 2) return;
            Vector3 a = world[0], b = world[n - 1];
            Vector3 flat = b - a;
            flat.y = 0f;
            Vector3 perp = flat.sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, flat.normalized) : Vector3.right;
            Vector3 pivot = (a + b) * 0.5f - perp;
            var local = new List<Vector3>(n);
            foreach (var p in world) local.Add(p - pivot);
            go.transform.SetPositionAndRotation(pivot, Quaternion.identity);
            RopeAlong(mesh, local, thick);
        }

        /// <summary>How far a piece's waist reaches out from its middle (m), for the turns of rope round it.</summary>
        static float WaistRadius(RagdollPawn p)
        {
            var c = p != null ? p.bodies[0].GetComponent<Collider>() : null;
            float r = c != null ? Mathf.Max(c.bounds.extents.x, c.bounds.extents.z) : 0.12f;
            return Mathf.Clamp(r, 0.08f, 0.2f);
        }

        // ---------------------------------------------------------------- the rope

        /// <summary>
        /// One strand of the bishop's rope as a real rope (10-26, 승규 님: "바닥에 통과 되면 안되는데 통과가 돼 밧줄이"; it was a
        /// curve worked out from its slack, which hung through the floor): points 8 cm apart joined by fixed lengths (Verlet),
        /// gravity, a little damping, the floor under every point - slack it lies down on the floor, taut it runs straight.
        /// Either end may be held (the hand, the waist) or free (the halves of a snapped rope).
        /// </summary>
        sealed class LassoStrand
        {
            const float Seg = 0.08f;
            readonly List<Vector3> p = new List<Vector3>(), prev = new List<Vector3>();
            float seg = Seg;
            static readonly Vector3 Gravity = new Vector3(0f, -9.81f, 0f);

            public List<Vector3> Points => p;
            public int Count => p.Count;
            public float Length => seg * Mathf.Max(0, p.Count - 1);

            /// <summary>Taut: straight from <paramref name="a"/> to <paramref name="b"/>, at rest (so it falls from there when it
            /// goes slack again).</summary>
            public void Straight(Vector3 a, Vector3 b)
            {
                int n = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(a, b) / Seg) + 1, 3, 120);
                p.Clear();
                prev.Clear();
                for (int i = 0; i < n; i++)
                {
                    Vector3 q = Vector3.Lerp(a, b, i / (n - 1f));
                    p.Add(q);
                    prev.Add(q);
                }
                seg = Mathf.Max(0.01f, Vector3.Distance(a, b) / (n - 1));
            }

            /// <summary>Start from these points (a snapped rope's half).</summary>
            public void Set(List<Vector3> from, int start, int end)
            {
                p.Clear();
                prev.Clear();
                for (int i = start; i <= end; i++) { p.Add(from[i]); prev.Add(from[i]); }
                seg = p.Count > 1 ? Mathf.Max(0.01f, Vector3.Distance(p[0], p[p.Count - 1]) / (p.Count - 1)) : Seg;
                for (int i = 1; i < p.Count; i++) seg = Mathf.Max(seg, Vector3.Distance(p[i - 1], p[i]));
            }

            public void Step(Vector3 a, Vector3 b, float length, float dt, bool pinA, bool pinB, float radius)
            {
                int want = Mathf.Clamp(Mathf.CeilToInt(length / Seg) + 1, 3, 120);
                if (p.Count == 0)
                    for (int i = 0; i < want; i++)
                    {
                        Vector3 q = Vector3.Lerp(a, b, i / (want - 1f));
                        p.Add(q);
                        prev.Add(q);
                    }
                // Rope paid out or taken in at the held end (the hand).
                // (Halfway to the next point, not on top of the hand: a link of no length gave the mesh no normal there, the
                // shader a NaN and the bloom a white blob over the rope - 승규 님's "빛이 나는 버그".)
                while (p.Count < want)
                {
                    Vector3 q = Vector3.Lerp(p[0], p[1], 0.5f), qp = Vector3.Lerp(prev[0], prev[1], 0.5f);
                    p.Insert(1, q);
                    prev.Insert(1, qp);
                }
                while (p.Count > want) { p.RemoveAt(1); prev.RemoveAt(1); }
                seg = Mathf.Max(0.01f, length / (p.Count - 1));
                int last = p.Count - 1;
                if (dt > 0f)
                {
                    float h = Mathf.Min(dt, 1f / 30f);
                    for (int i = 0; i <= last; i++)
                    {
                        if ((i == 0 && pinA) || (i == last && pinB)) continue;
                        Vector3 v = (p[i] - prev[i]) * 0.98f;
                        prev[i] = p[i];
                        p[i] = p[i] + v + Gravity * (h * h);
                    }
                }
                if (pinA) p[0] = prev[0] = a;
                if (pinB) p[last] = prev[last] = b;
                for (int k = 0; k < 24; k++)
                {
                    for (int i = 0; i < last; i++)
                    {
                        Vector3 d = p[i + 1] - p[i];
                        float m = d.magnitude;
                        if (m < 1e-5f) continue;
                        Vector3 fix = d * ((m - seg) / m);
                        bool holdA = i == 0 && pinA, holdB = i + 1 == last && pinB;
                        if (holdA && holdB) continue;
                        if (holdA) p[i + 1] -= fix;
                        else if (holdB) p[i] += fix;
                        else { p[i] += fix * 0.5f; p[i + 1] -= fix * 0.5f; }
                    }
                    if (pinA) p[0] = a;
                    if (pinB) p[last] = b;
                }
                // The floor: the rope lies on it and drags over it (friction), never through it.
                for (int i = 0; i <= last; i++)
                {
                    if ((i == 0 && pinA) || (i == last && pinB)) continue;
                    Vector3 q = p[i];
                    if (Physics.Raycast(q + Vector3.up * 0.5f, Vector3.down, out var hit, 1.2f, ~0, QueryTriggerInteraction.Ignore)
                        && !RagdollPawn.ColliderOwner.ContainsKey(hit.collider) && q.y < hit.point.y + radius)
                    {
                        q.y = hit.point.y + radius;
                        p[i] = q;
                        Vector3 pv = prev[i];
                        prev[i] = new Vector3(Mathf.Lerp(pv.x, q.x, 0.3f), q.y, Mathf.Lerp(pv.z, q.z, 0.3f));
                    }
                }
            }
        }

        // ---------------------------------------------------------------- in the bishop's hands: the coil, the swing, the throw

        /// <summary>One run of rope drawn along points: cleaned of points on top of each other (a link of no length: no normal, a NaN, a
        /// white blob in the bloom), hidden when there is nothing of it.</summary>
        void DrawRope(GameObject go, Mesh mesh, List<Vector3> pts, float thick)
        {
            ropeClean.Clear();
            float total = 0f;
            foreach (var q in pts)
            {
                if (float.IsNaN(q.x + q.y + q.z) || float.IsInfinity(q.x + q.y + q.z)) continue;
                int n = ropeClean.Count;
                if (n > 0 && (q - ropeClean[n - 1]).sqrMagnitude < 0.006f * 0.006f) continue;
                if (n > 0) total += Vector3.Distance(q, ropeClean[n - 1]);
                ropeClean.Add(q);
            }
            bool some = ropeClean.Count >= 2 && total > 0.03f;
            if (go.activeSelf != some) go.SetActive(some);
            if (some) LassoRun(go, mesh, ropeClean, thick);
        }
        readonly List<Vector3> ropeClean = new List<Vector3>();

        /// <summary>The noose: from its knot round and back to it, lying in the plane of <paramref name="ahead"/> and <paramref name="side"/>.</summary>
        static void Noose(List<Vector3> to, Vector3 knot, Vector3 ahead, Vector3 side, float r)
        {
            Vector3 middle = knot + ahead * r;
            for (int i = 0; i <= 18; i++)
            {
                float a = i / 18f * Mathf.PI * 2f;
                to.Add(middle - ahead * (Mathf.Cos(a) * r) + side * (Mathf.Sin(a) * r * 0.86f));
            }
        }

        /// <summary>
        /// What the bishop holds: aiming, the spare rope coiled in its left hand and the noose hanging from its right; swinging, the noose
        /// round over its head on a length of rope, dragging behind the arm (R1250, the user: "그냥 크게 팔을 천천히 휘두르면서 휘릭 하고
        /// 발사하는 느낌"); thrown, the noose flying ahead of the rope that runs out of the coil after it, in a flat arc with waves
        /// running along it; and, let go, the rope drawn back in. The rope that has caught is <see cref="RopeFx"/>.
        /// </summary>
        void BishopLassoFx(RagdollPawn b)
        {
            if (b.BishopLassoPhase == LassoPhase.None && b.SkillStage != SkillStage.Windup) return;
            kit.Keep(b, "bishop lasso", () =>
            {
                var fx = new Kit.Fx();
                // 0 the coil in the left hand, 1 the rope between the hands, 2 the rope out of the right hand (and the noose), 3 the loose tail.
                var names = new[] { "Bishop rope coil in hand", "Bishop rope between the hands", "Bishop rope", "Bishop rope tail" };
                var meshes = new Mesh[4];
                var objs = new GameObject[4];
                for (int i = 0; i < 4; i++)
                {
                    meshes[i] = new Mesh { name = names[i], hideFlags = HideFlags.HideAndDontSave };
                    meshes[i].MarkDynamic();
                    objs[i] = LassoObject(names[i], meshes[i], b);
                    objs[i].SetActive(false);
                }
                fx.end = () =>
                {
                    foreach (var o in objs) if (o != null) Destroy(o);
                    foreach (var m in meshes) Destroy(m);
                };
                var back = new LassoStrand();
                var tail = new LassoStrand();
                var pts = new List<Vector3>();
                float wave = Random.Range(0f, 10f), coil = -1f;
                Vector3 nooseAt = default, nooseWas = default;
                const float Held = 0.05f;   // its thickness in the hands (m)
                fx.step = (x, d) =>
                {
                    if (b == null || !kit.Held(x)) return false;
                    var s = Params;
                    var phase = b.BishopLassoPhase;
                    float t = b.BishopLassoTime;
                    wave += d;
                    Vector3 handL = b.bodies[(int)BodyId.HandL].position, handR = b.bodies[(int)BodyId.HandR].position;
                    Vector3 fwd = Flat(b.Facing).sqrMagnitude > 1e-4f ? Flat(b.Facing).normalized : Vector3.forward, right = Vector3.Cross(Vector3.up, fwd);
                    bool ready = phase == LassoPhase.None, swing = phase == LassoPhase.Swing || (phase == LassoPhase.Fly && s != null && t < s.ropeFlick), fly = phase == LassoPhase.Fly && !swing;
                    bool coiled = ready || swing || fly;
                    // The spare rope: fewer turns as it runs out.
                    float turns = fly ? Mathf.Lerp(3.5f, 1.5f, Mathf.Clamp01(t / 0.35f)) : 3.5f;
                    if (coiled)
                    {
                        if (Mathf.Abs(turns - coil) > 0.2f) RopeCoil(meshes[0], 0.085f, 0.08f, coil = turns, 0.045f);
                        objs[0].transform.SetPositionAndRotation(handL + Vector3.down * 0.07f, Quaternion.LookRotation(fwd, right));
                    }
                    if (objs[0].activeSelf != coiled) objs[0].SetActive(coiled);
                    pts.Clear();
                    if (coiled)
                        for (int j = 0; j <= 14; j++)
                        {
                            float u = j / 14f, bow = 4f * u * (1f - u);
                            pts.Add(Vector3.Lerp(handL + Vector3.down * 0.02f, handR, u) + Vector3.down * ((ready ? 0.12f : 0.07f) * bow) + fwd * (0.05f * bow));
                        }
                    DrawRope(objs[1], meshes[1], pts, Held);
                    pts.Clear();
                    if (ready)
                    {
                        // The noose hanging from the right hand, swaying a little.
                        float sway = Mathf.Sin(kit.Clock * 3f) * 0.12f;
                        Vector3 hang = (Vector3.down + fwd * (0.18f + sway)).normalized, knot = handR + hang * 0.07f;
                        pts.Add(handR);
                        Noose(pts, knot, hang, right, 0.14f);
                        nooseAt = nooseWas = knot;
                        DrawRope(objs[2], meshes[2], pts, Held);
                    }
                    else if (swing && s != null)
                    {
                        // Round over the head, a little behind the hand; a wide loop, flat in the air, on half a metre of rope.
                        float turn = RagdollPawn.LassoRound(s, phase == LassoPhase.Swing ? t : s.ropeSwing) * 360f, grow = phase == LassoPhase.Swing ? Mathf.Clamp01(t / 0.22f) : 1f, whip = 0f;
                        if (phase == LassoPhase.Fly) whip = Mathf.Clamp01(t / Mathf.Max(0.02f, s.ropeFlick));
                        float ang = (turn - Mathf.Lerp(70f, 40f, whip) + 130f * whip) * Mathf.Deg2Rad;
                        Vector3 top = b.Hips.position + Vector3.up * (1.12f + 0.06f * Mathf.Sin(ang * 1f));
                        Vector3 way = right * Mathf.Cos(ang) + fwd * Mathf.Sin(ang), ahead = -right * Mathf.Sin(ang) + fwd * Mathf.Cos(ang);
                        Vector3 want = top + way * Mathf.Lerp(0.3f, 0.78f, grow);
                        nooseAt = Vector3.Lerp(nooseAt, want, grow >= 1f ? 1f : 1f - Mathf.Exp(-18f * d));
                        Vector3 elbow = Vector3.Lerp(handR, nooseAt, 0.5f) + (Vector3.Lerp(handR, nooseAt, 0.5f) - top).normalized * (0.16f * grow);
                        for (int j = 0; j <= 10; j++)
                        {
                            float u = j / 10f;
                            pts.Add((1f - u) * (1f - u) * handR + 2f * u * (1f - u) * elbow + u * u * nooseAt);
                        }
                        // (Its far side hangs back from where it goes, tipped a little out by the swing.)
                        Vector3 trail = (way * 0.75f - ahead * 0.65f).normalized;
                        Noose(pts, nooseAt, trail, Vector3.Cross(Vector3.up, trail).normalized + Vector3.up * 0.12f, Mathf.Lerp(0.14f, 0.27f, grow));
                        DrawRope(objs[2], meshes[2], pts, Held);
                    }
                    else if (fly)
                    {
                        // In a flat arc down onto what it was thrown at (drawn only: what it catches is the straight line), the loop open
                        // ahead, waves running back along the rope to the hand.
                        Vector3 tip = b.BishopLassoTip, hands = b.LassoHands;
                        var aimed = b.BishopLassoAim;
                        float total = aimed != null ? Vector3.Distance(hands, aimed.LassoBelly) : b.BishopLassoThrown;
                        float gone = Mathf.Clamp01(Vector3.Distance(hands, tip) / Mathf.Max(0.5f, total));
                        tip += Vector3.up * (2f * Mathf.Sqrt(gone) * (1f - gone) * Mathf.Clamp01(total / 3f));
                        float leave = Mathf.Clamp01((t - (s != null ? s.ropeFlick : 0f)) / 0.1f);
                        tip = Vector3.Lerp(nooseAt, tip, leave * (2f - leave));
                        Vector3 along = tip - nooseWas;
                        along = along.sqrMagnitude > 1e-5f ? along.normalized : fwd;
                        nooseWas = tip;
                        Vector3 across = Vector3.Cross(Vector3.up, along);
                        across = across.sqrMagnitude > 1e-4f ? across.normalized : right;
                        float span = Vector3.Distance(handR, tip);
                        int n = Mathf.Clamp(Mathf.CeilToInt(span / 0.08f), 6, 90);
                        for (int j = 0; j <= n; j++)
                        {
                            float u = j / (float)n, bow = 4f * u * (1f - u);
                            Vector3 q = Vector3.Lerp(handR, tip, u) + Vector3.down * (0.05f * span * bow);
                            q += across * (0.075f * bow * Mathf.Sin(u * span * 5f - wave * 26f)) + Vector3.up * (0.06f * bow * Mathf.Cos(u * span * 5f - wave * 26f));
                            pts.Add(q);
                        }
                        Vector3 flat = Vector3.Slerp(along, Flat(along).normalized, 0.5f);
                        Noose(pts, tip, flat, across, Mathf.Lerp(0.27f, 0.2f, gone));
                        DrawRope(objs[2], meshes[2], pts, LassoThick);
                    }
                    else if (phase == LassoPhase.Rewind || phase == LassoPhase.Snap)
                    {
                        float span = Vector3.Distance(handR, b.BishopLassoTip);
                        back.Step(handR, b.BishopLassoTip, Mathf.Max(0.1f, span * 1.1f), d, true, true, LassoThick * 0.5f);
                        DrawRope(objs[2], meshes[2], back.Points, LassoThick);
                    }
                    else DrawRope(objs[2], meshes[2], pts, Held);
                    // What it has taken in hangs from the rear hand and lies at its feet while it holds the rope.
                    var rope = b.BishopRope;
                    pts.Clear();
                    if (rope != null && !coiled)
                    {
                        float spare = Mathf.Clamp(4.5f - rope.Length, 0.4f, 0.9f);
                        tail.Step(RearHand(b), handL, spare, d, true, false, 0.025f);
                        DrawRope(objs[3], meshes[3], tail.Points, Held);
                    }
                    else DrawRope(objs[3], meshes[3], pts, Held);
                    return true;
                };
                return fx;
            });
        }

        /// <summary>The hand nearer the bishop's own body, where the rope it holds ends (the other is out along the rope).</summary>
        static Vector3 RearHand(RagdollPawn b)
        {
            Vector3 l = b.bodies[(int)BodyId.HandL].position, r = b.bodies[(int)BodyId.HandR].position;
            var rope = b.BishopRope;
            Vector3 way = rope != null ? rope.NextFrom(b) - b.LassoHands : b.Facing;
            return Vector3.Dot(l - r, way) > 0.02f ? r : l;
        }

        // ---------------------------------------------------------------- the rope out of its hands (R1250)

        /// <summary>Every rope that has caught on something, held or tied (each frame).</summary>
        void WatchRopes()
        {
            foreach (var r in SkillRope.Live) if (r != null) RopeFx(r);
        }

        /// <summary>
        /// One real rope: from the hands (or its peg) round what it is bent round to the waist of the one on it (or the place it is hooked).
        /// Taut it runs straight and hums, and swings like a string where someone ran into it; slack it sags and lies on the
        /// floor. Round a waist it goes in turns of the same rope, more of them down his legs as he is wound up; a peg in the
        /// floor or in a wall is a wooden stake with the rope wound round it.
        /// </summary>
        void RopeFx(SkillRope r)
        {
            kit.Keep(r, "bishop rope", () =>
            {
                var fx = new Kit.Fx();
                var by = r.Owner;
                // 0 the rope; 1, 2 the turns at its far and its near end.
                var names = new[] { "Bishop rope", "Bishop rope round the waist", "Bishop rope, the near knot" };
                var meshes = new Mesh[3];
                var objs = new GameObject[3];
                for (int i = 0; i < 3; i++)
                {
                    meshes[i] = new Mesh { name = names[i], hideFlags = HideFlags.HideAndDontSave };
                    meshes[i].MarkDynamic();
                    objs[i] = LassoObject(names[i], meshes[i], by);
                    objs[i].SetActive(false);
                }
                var stakes = new Kit.Prop[2];
                var driven = new float[2];
                fx.end = () =>
                {
                    foreach (var o in objs) if (o != null) Destroy(o);
                    foreach (var m in meshes) Destroy(m);
                };
                var strand = new LassoStrand();
                var pts = new List<Vector3>();
                var built = new Vector2[3];
                float wave = Random.Range(0f, 10f), tie = Params != null ? Params.bishopHeight : 0.25f;
                fx.step = (x, d) =>
                {
                    if (r == null || !kit.Held(x)) return false;
                    wave += d;
                    r.Lay();   // (a client's copy: its ends where the pieces are drawn now)
                    var path = r.Path;
                    if (path.Count < 2) return true;
                    bool held = r.A.kind == RopeEndKind.Hands && r.A.piece != null;
                    Vector3 from = path[0], to = path[path.Count - 1];
                    pts.Clear();
                    float stretch = r.Stretch, thick = LassoThick * (1f - 0.12f * Mathf.Clamp01(stretch));
                    if (held)
                    {
                        // Through both hands and out.
                        var b = r.A.piece;
                        Vector3 rear = RearHand(b), l = b.bodies[(int)BodyId.HandL].position, rr = b.bodies[(int)BodyId.HandR].position;
                        pts.Add(rear);
                        from = (rear - l).sqrMagnitude < 1e-6f ? rr : l;
                    }
                    if (stretch < -0.04f && r.Bends == 0)
                    {
                        strand.Step(from, to, Mathf.Max(Vector3.Distance(from, to) + 0.03f, r.Rest), d, true, true, LassoThick * 0.5f);
                        pts.AddRange(strand.Points);
                    }
                    else
                    {
                        if (r.Bends == 0) strand.Straight(from, to);
                        float slack = Mathf.Max(0f, -stretch), whole = Mathf.Max(0.1f, r.Length);
                        for (int i = 1; i < path.Count; i++)
                        {
                            Vector3 a = i == 1 ? from : path[i - 1], z = path[i];
                            float leg = Vector3.Distance(a, z);
                            if (leg < 0.01f) continue;
                            float sag = Mathf.Sqrt(0.375f * leg * (slack * leg / whole));
                            int n = Mathf.Clamp(Mathf.CeilToInt(leg / 0.09f), 3, 80);
                            Vector3 along = (z - a) / leg, across = Vector3.Cross(Vector3.up, along);
                            across = across.sqrMagnitude > 1e-4f ? across.normalized : Vector3.right;
                            for (int j = i == 1 ? 0 : 1; j <= n; j++)
                            {
                                float u = j / (float)n, bow = 4f * u * (1f - u);
                                Vector3 q = Vector3.Lerp(a, z, u);
                                if (sag > 0.01f)
                                {
                                    q += Vector3.down * (sag * bow);
                                    Vector3 floor = Kit.FloorUnder(q + Vector3.up * sag, 0.6f);
                                    q.y = Mathf.Max(q.y, Mathf.Min(floor.y + LassoThick * 0.5f, Mathf.Lerp(a.y, z.y, u)));
                                }
                                else if (stretch > 0f) q += across * ((0.003f + 0.006f * Mathf.Clamp01(stretch)) * Mathf.Sin(wave * 90f) * bow);
                                pts.Add(q);
                            }
                        }
                    }
                    // Run into: it swings like a plucked string.
                    float since = Time.time - r.TwangAt;
                    if (since < 0.9f && since >= 0f)
                    {
                        float amp = 0.2f * Mathf.Exp(-since * 4.5f) * Mathf.Cos(since * 55f);
                        Vector3 mid = r.TwangPoint;
                        float reach = Mathf.Max(0.4f, 0.5f * Vector3.Distance(from, to));
                        for (int i = 1; i < pts.Count - 1; i++)
                            pts[i] += r.TwangWay * (amp * Mathf.Clamp01(1f - Vector3.Distance(pts[i], mid) / reach) * Mathf.Clamp01(Mathf.Min(i, pts.Count - 1 - i) / 4f));
                    }
                    DrawRope(objs[0], meshes[0], pts, thick);
                    End(0, r.B, to, path[path.Count - 2], r.Turns);
                    End(1, r.A, path[0], path[1], 0f);
                    return true;

                    void End(int k, in SkillRope.End e, Vector3 at, Vector3 next, float turns)
                    {
                        var go = objs[1 + k];
                        if (e.kind == RopeEndKind.Hands)
                        {
                            if (go.activeSelf) go.SetActive(false);
                            return;
                        }
                        Vector3 way = Flat(next - at);
                        way = way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.forward;
                        if (!go.activeSelf) go.SetActive(true);
                        if (e.kind == RopeEndKind.Piece)
                        {
                            var on = e.piece;
                            if (on == null) return;
                            float wound = Mathf.Abs(turns), rad = WaistRadius(on) + thick * 0.5f;
                            float loops = 2f + 2f * Mathf.Floor(wound * 4f) * 0.25f;
                            if ((built[1 + k] - new Vector2(rad, loops)).sqrMagnitude > 1e-5f)
                            {
                                RopeCoil(meshes[1 + k], rad, 0.05f * loops, loops, thick);
                                built[1 + k] = new Vector2(rad, loops);
                            }
                            // (Down his legs as it grows, and lying down with him.)
                            Vector3 up = on.bodies[0].rotation * Vector3.up;
                            Quaternion stand = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.LookRotation(way, Vector3.up);
                            go.transform.SetPositionAndRotation(on.LassoBelly - up * (0.012f * (loops - 2f)), stand);
                            return;
                        }
                        // A stake, driven in as the rope catches (three frames).
                        var stake = stakes[k];
                        if (stake == null)
                        {
                            stake = stakes[k] = StakeProp(tie, "Bishop rope stake");
                            x.props.Add(stake);
                        }
                        driven[k] += d;
                        float u = Mathf.Clamp01(driven[k] / (StakeDriveFrames * Frame));
                        Vector3 out0 = e.on != null ? e.on.TransformDirection(e.localNormal) : e.normal;
                        out0 = e.peg ? Vector3.up : out0.sqrMagnitude > 1e-4f ? out0.normalized : Vector3.up;
                        // It leans away from the pull.
                        Vector3 stem = (out0 * 5f - (e.peg ? way : Vector3.down) * 0.6f).normalized;
                        stake.t.SetPositionAndRotation(at - stem * tie + stem * (StakeDrive * (1f - u * u)), Quaternion.FromToRotation(Vector3.up, stem));
                        stake.Apply();
                        if (built[1 + k].x != 0.058f)
                        {
                            RopeCoil(meshes[1 + k], 0.058f, 0.07f, 2.2f, LassoThick * 0.8f);
                            built[1 + k] = new Vector2(0.058f, 2.2f);
                        }
                        go.transform.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.up, stem));
                    }
                };
                return fx;
            });
        }

        // ---------------------------------------------------------------- its aim

        /// <summary>While the bishop aims and swings, on its own screen (R1227, the user 2026-12-29: "비숍도 네모 칸으로 해줘서 조준 표시 해줘"): a square as
        /// the rook's - where the rope would end, on the floor or on a wall, and under the enemy it would catch, a little red.</summary>
        void BishopLassoAim(RagdollPawn b)
        {
            if (b.SkillStage != SkillStage.Windup && b.BishopLassoPhase != LassoPhase.Swing) return;
            if (b != Viewer || NoAim) return;
            kit.Keep(b, "bishop lasso aim", () =>
            {
                var fx = new Kit.Fx();
                RagdollPawn marked = null;
                float markStart = 0f;
                var cell = new FloorMarks(this, fx, 1, b);
                Vector3 cellAt = default, cellWay = default, cellUp = Vector3.up;
                bool cellOn = false;
                fx.step = (x, d) =>
                {
                    if (b == null || !kit.Held(x)) return false;
                    float fade = Mathf.Clamp01(x.age / (4f * Frame));
                    var target = b.BishopLassoAim;
                    if (target != marked) { marked = target; markStart = x.age; }
                    cell.taken = Taken(cell.taken, target != null, d);
                    Vector3 at = default, up = Vector3.up;
                    bool some = target != null || b.BishopLassoEnd(out at, out up);
                    if (target != null) at = RealGround(target.FeetPoint + Vector3.up * 0.4f);
                    if (!some)
                    {
                        cell.Hide(0);
                        cellOn = false;
                        return true;
                    }
                    // It slides from place to place (0.1 s or so); under one that walks it keeps up.
                    Vector3 way = FlatDirOr(at - b.Hips.position);
                    float ease = cellOn ? 1f - Mathf.Exp(-(target != null && x.age - markStart > 0.15f ? 60f : 24f) * d) : 1f;
                    cellAt = Vector3.Lerp(cellAt, at, ease);
                    cellWay = cellOn ? Vector3.Slerp(cellWay, way, ease) : way;
                    cellUp = Vector3.Slerp(cellUp, up, ease);
                    cellOn = true;
                    // (on a wall it hangs straight, and small enough for a pillar's face)
                    bool wall = cellUp.y < 0.6f;
                    cell.Draw(0, cellAt, wall ? Vector3.up : FlatDirOr(cellWay), wall ? 0.6f : 1f, 0.75f, fade, 1f, cellUp);
                    return true;
                };
                return fx;
            });
        }

        // ---------------------------------------------------------------- its moments

        void BishopRopeHookFx(SkillFxEvent e)
        {
            // Hemp fibres knocked off as it wraps round, a jolt.
            RealChips(e.at, Vector3.up + e.dir * 0.3f, LassoFibre(e.by) * 1.3f, 6, 1.6f);
            HitStop(3f * Frame);
            Shake(0.05f, 6f * Frame);
        }

        void BishopRopeSnapFx(SkillFxEvent e)
        {
            // Snapped: a burst of hemp fibres where it broke, a jolt (no flash: 승규 님 "불빛도 지워줘").
            RealChips(e.at, Vector3.up * 0.6f + Random.insideUnitSphere * 0.4f, LassoFibre(e.by) * 1.4f, 14, 3f);
            // R996: the tarred rope's gold yarn flies too.
            if (Dress(e.by) != null && e.by.Team == ChessFight.Gameplay.Teams.Black)
                RealChips(e.at, Vector3.up * 0.6f + Random.insideUnitSphere * 0.4f, LassoGoldYarn, 4, 3f);
            HitStop(4f * Frame);
            Shake(0.12f, 10f * Frame);
        }

        /// <summary>R1250: caught on the floor or a wall - splinters off it.</summary>
        void RopeAnchorFx(SkillFxEvent e)
        {
            RealChips(e.at + e.dir * 0.05f, e.dir + Vector3.up * 0.3f, FloorColor(e.at), 7, 2.2f);
            RealPuff(e.at, CmDust, 3, 0.18f, 0.2f, 0.4f, 0.25f);
            JyShake(e.at, 0.04f);
        }

        /// <summary>R1250: slammed down (2) or against a wall on the way (3).</summary>
        void RopeSlamFx(SkillFxEvent e)
        {
            if (e.count < 2 || e.target == null) return;
            RealThrownDown(e.target);
            if (e.count == 3) RealChips(e.at, -e.dir + Vector3.up * 0.4f, FloorColor(e.at), 10, 3f);
            else RealDustRing(FloorUnder(e.target), 10, 0.5f, 0.3f);
            HitStop(5f * Frame);
            Shake(0.14f, 10f * Frame);
        }

        /// <summary>R1250: hauled off his feet (1, 2), into the pillar (3).</summary>
        void RopeYankFx(SkillFxEvent e)
        {
            if (e.count == 0 || e.target == null) return;
            if (e.count == 3)
            {
                RealChips(e.at, e.dir + Vector3.up * 0.5f, FloorColor(e.at), 12, 3.4f);
                RealPuff(e.at, CmDust, 6, 0.3f, 0.3f, 0.5f, 0.3f);
                HitStop(5f * Frame);
                JyShake(e.at, 0.14f);
                return;
            }
            RealLowDust(FloorUnder(e.target), 0.7f, 0.22f, 8, 0.24f);
            RealChips(e.at, e.dir + Vector3.up * 0.4f, LassoFibre(e.by) * 1.3f, 8, 2.4f);
            HitStop(4f * Frame);
            Shake(0.09f, 8f * Frame);
        }

        /// <summary>R1250: over the rope and onto his face (or, by the neck, onto his back).</summary>
        void RopeTripFx(SkillFxEvent e)
        {
            SkillRope.HearTrip(e.by, e.at, e.dir);
            if (e.target == null) return;
            RealLowDust(FloorUnder(e.target) + e.dir * 0.4f, 0.8f, 0.22f, 8, 0.24f);
            RealChips(e.at, Vector3.up + e.dir * 0.6f, LassoFibre(e.by) * 1.3f, 6, 2f);
            HitStop(2f * Frame);
            JyShake(e.at, 0.05f);
        }

        void RopeWoundFx(SkillFxEvent e)
        {
            if (e.target == null) return;
            RealLowDust(FloorUnder(e.target), 0.8f, 0.24f, 9, 0.24f);
            HitStop(4f * Frame);
            JyShake(e.at, 0.08f);
        }

        void RopeTieFx(SkillFxEvent e)
        {
            if (e.count == 0) return;
            RealChips(e.at, Vector3.up, e.count == 3 ? LassoFibre(e.by) * 1.3f : FloorColor(e.at), 6, 1.8f);
            if (e.count != 3) RealPuff(e.at + Vector3.down * 0.2f, CmDust, 3, 0.16f, 0.18f, 0.35f, 0.2f);
        }

        void RopeLooseFx(SkillFxEvent e) => RealChips(e.at, Vector3.up * 0.5f + Random.insideUnitSphere * 0.4f, LassoFibre(e.by) * 1.3f, 8, 1.6f);
    }
}
