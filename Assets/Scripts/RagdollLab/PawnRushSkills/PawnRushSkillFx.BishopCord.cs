using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The bishop's rope drawn (10-26, RagdollPawn.BishopCord.cs; 승규 님: "소드파이트에서 비숍이 구원의 손 할 때 밧줄 그걸로 … 실사에
    /// 맞게"). The Sword Fight rescue rope's look (SwordFightSkillFx.RopeHand.cs): a real three-strand hemp rope, dark and
    /// weathered so it reads on the light squares and the ivory pieces, built along its curve each frame, falling and lying on
    /// the floor (<see cref="LassoStrand"/>). R1250 (the user 2026-12-30): one rope instead of the X - swung round over the
    /// head in a wide noose and thrown (<see cref="BishopCordFx"/>); caught, it goes round the pillars, winds round legs and
    /// is tied to stakes (<see cref="RopeFx"/>, a drawing of <see cref="SkillRope"/>).
    /// No lights anywhere (10-26, 승규 님: "불빛도 지워줘").
    /// </summary>
    public partial class PawnRushSkillFx
    {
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
        void BishopCordFx(RagdollPawn b)
        {
            if (b.BishopCordPhase == CordPhase.None && b.SkillStage != SkillStage.Windup) return;
            kit.Keep(b, "bishop cord", () =>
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
                    var phase = b.BishopCordPhase;
                    float t = b.BishopCordTime;
                    wave += d;
                    Vector3 handL = b.bodies[(int)BodyId.HandL].position, handR = b.bodies[(int)BodyId.HandR].position;
                    Vector3 fwd = Flat(b.Facing).sqrMagnitude > 1e-4f ? Flat(b.Facing).normalized : Vector3.forward, right = Vector3.Cross(Vector3.up, fwd);
                    bool ready = phase == CordPhase.None, swing = phase == CordPhase.Swing || (phase == CordPhase.Fly && s != null && t < s.ropeFlick), fly = phase == CordPhase.Fly && !swing;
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
                        float turn = RagdollPawn.CordRound(s, phase == CordPhase.Swing ? t : s.ropeSwing) * 360f, grow = phase == CordPhase.Swing ? Mathf.Clamp01(t / 0.22f) : 1f, whip = 0f;
                        if (phase == CordPhase.Fly) whip = Mathf.Clamp01(t / Mathf.Max(0.02f, s.ropeFlick));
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
                        Vector3 tip = b.BishopCordTip, hands = b.LassoHands;
                        var aimed = b.BishopCordAim;
                        float total = aimed != null ? Vector3.Distance(hands, aimed.LassoBelly) : b.BishopCordThrown;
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
                    else if (phase == CordPhase.Rewind || phase == CordPhase.Snap)
                    {
                        float span = Vector3.Distance(handR, b.BishopCordTip);
                        back.Step(handR, b.BishopCordTip, Mathf.Max(0.1f, span * 1.1f), d, true, true, LassoThick * 0.5f);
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
            foreach (var r in SkillRope.Live)
            {
                if (r == null || StoleDraws(r)) continue;
                if (StoleOn) StoleTiedFx(r);   // (PawnRushSkillFx.BishopStole.Tied.cs)
                else RopeFx(r);
            }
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
                    RopeLine(r, strand, pts, wave, d, from, to);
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

        /// <summary>The middle line of a rope as it lies now, added to <paramref name="pts"/>: round what it is bent round, sagging onto the floor where it
        /// is slack, humming where it is taut, swinging (<paramref name="swing"/> m, <paramref name="beat"/> quick) where someone ran into it.</summary>
        static void RopeLine(SkillRope r, LassoStrand strand, List<Vector3> pts, float wave, float d, Vector3 from, Vector3 to, float swing = 0.2f, float beat = 55f)
        {
            var path = r.Path;
            float stretch = r.Stretch;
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
                    Vector3 a = i == 1 ? from : path[i - 1], z = i == path.Count - 1 ? to : path[i];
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
                float amp = swing * Mathf.Exp(-since * 4.5f) * Mathf.Cos(since * beat);
                Vector3 mid = r.TwangPoint;
                float reach = Mathf.Max(0.4f, 0.5f * Vector3.Distance(from, to));
                for (int i = 1; i < pts.Count - 1; i++)
                    pts[i] += r.TwangWay * (amp * Mathf.Clamp01(1f - Vector3.Distance(pts[i], mid) / reach) * Mathf.Clamp01(Mathf.Min(i, pts.Count - 1 - i) / 4f));
            }
        }

        // ---------------------------------------------------------------- its aim

        /// <summary>While the bishop aims and swings, on its own screen (R1227, the user 2026-12-29: "비숍도 네모 칸으로 해줘서 조준 표시 해줘"): a square as
        /// the rook's - where the rope would end, on the floor or on a wall, and under the enemy it would catch, a little red.</summary>
        void BishopCordAim(RagdollPawn b)
        {
            if (b.SkillStage != SkillStage.Windup && b.BishopCordPhase != CordPhase.Swing) return;
            if (b != Viewer || NoAim) return;
            kit.Keep(b, "bishop cord aim", () =>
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
                    var target = b.BishopCordAim;
                    if (target != marked) { marked = target; markStart = x.age; }
                    cell.taken = Taken(cell.taken, target != null, d);
                    Vector3 at = default, up = Vector3.up;
                    bool some = target != null || b.BishopCordEnd(out at, out up);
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
            if (e.target == null) return;
            if (StoleOn && e.count != 2)
            {
                if (e.count == 3) StoleWallFx(e);
                else StoleWhirlFx(e);
                return;
            }
            if (e.count < 2) return;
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
