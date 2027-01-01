using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Kit = ChessFight.RagdollLab.SkillInkKit;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The bishop's stole where it hangs by itself (R1250, the user 2027-01-01; the look: PawnRushSkillFx.BishopStole.cs). Tied to a
    /// stake or to a second enemy it is the same broad band, wound round whoever is on it; between two places of the course it is wrung
    /// into a thin cord to trip over, the gold of its edges running round it. Its broad ends with the cross hang from the knots.
    /// PROTOTYPE, only while <see cref="PawnRushSkillParams.ropeStole"/>; otherwise the rope is drawn (RopeFx).
    /// </summary>
    public partial class PawnRushSkillFx
    {
        const float StoleCord = 0.021f;   // half as thick as the wrung cloth is (m)
        const float StoleWrung = 4.2f;    // how many times a metre it is turned
        const float StoleKnot = 0.046f;   // round a stake (m)

        /// <summary>A stole of this bishop's is tied somewhere.</summary>
        static bool StoleLent(RagdollPawn b)
        {
            foreach (var r in SkillRope.Live) if (r != null && r.Tied && r.Owner == b) return true;
            return false;
        }

        /// <summary>One end of it: the turns round a piece or a stake, and the broad end that hangs off them.</summary>
        sealed class StoleEnd
        {
            public const int Rows = 9;
            public readonly StoleCloth cloth = new StoleCloth(Rows);
            public readonly List<StoleRow> turns = new List<StoleRow>();
            public float turn0 = -1000f, driven;
            public bool hung;
            public Kit.Prop stake;
        }

        void StoleTiedFx(SkillRope r)
        {
            kit.Keep(r, "bishop stole tied", () =>
            {
                StoleMaterials();
                var fx = new Kit.Fx();
                var drawn = new StoleMesh();
                var go = new GameObject("Bishop stole, tied", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(kit.root, false);
                go.GetComponent<MeshFilter>().sharedMesh = drawn.mesh;
                var skin = go.GetComponent<MeshRenderer>();
                skin.sharedMaterials = new[] { stoleBand, stoleEnd };
                skin.shadowCastingMode = ShadowCastingMode.On;
                skin.receiveShadows = false;
                fx.end = () =>
                {
                    if (go != null) Destroy(go);
                    Destroy(drawn.mesh);
                };
                var strand = new LassoStrand();
                var line = new List<Vector3>();
                var fine = new List<Vector3>();
                var rows = new List<StoleRow>();
                var far = new StoleEnd();    // the end that was thrown
                var near = new StoleEnd();   // the bishop's
                var lies = new float[12];
                float wave = Random.Range(0f, 10f), wrung = 0f, tie = Params != null ? Params.bishopHeight : 0.25f;
                fx.step = (x, d) =>
                {
                    if (r == null || !kit.Held(x)) return false;
                    wave += d;
                    r.Lay();   // (a client's copy: its ends where the pieces are drawn now)
                    var path = r.Path;
                    if (path.Count < 2) return true;
                    bool leash = r.A.kind == RopeEndKind.Piece || r.B.kind == RopeEndKind.Piece;
                    wrung = Mathf.MoveTowards(wrung, leash ? 0f : 1f, d / 0.35f);
                    float round = Mathf.SmoothStep(0f, 1f, wrung), stretch = Mathf.Max(0f, r.Stretch), tight = Mathf.Clamp01(stretch / 1.6f);
                    drawn.Begin();
                    Vector3 from = path[0], to = path[path.Count - 1];
                    line.Clear();
                    End(far, r.B, path[path.Count - 2], r.Turns, ref to);
                    End(near, r.A, path[1], 0f, ref from);
                    RopeLine(r, strand, line, wave, d, from, to, 0.32f, 32f);
                    Band();
                    drawn.Done();
                    return true;

                    // ---- the band between the ends

                    void Band()
                    {
                        // Finer, and rounded.
                        fine.Clear();
                        float step = Mathf.Lerp(0.05f, 0.022f, round);
                        for (int i = 0; i + 1 < line.Count; i++)
                        {
                            Vector3 p0 = line[Mathf.Max(i - 1, 0)], p1 = line[i], p2 = line[i + 1], p3 = line[Mathf.Min(i + 2, line.Count - 1)];
                            float leg = Vector3.Distance(p1, p2);
                            if (leg < 1e-3f) continue;
                            int n = Mathf.Clamp(Mathf.CeilToInt(leg / step), 1, 40);
                            // (round what it is bent round it keeps its corner)
                            bool sharp = r.Bends > 0 && (Vector3.Angle(p1 - p0, p2 - p1) > 25f || Vector3.Angle(p2 - p1, p3 - p2) > 25f);
                            for (int j = 0; j < n; j++) fine.Add(sharp ? Vector3.Lerp(p1, p2, j / (float)n) : StoleRound(p0, p1, p2, p3, j / (float)n));
                        }
                        fine.Add(line[line.Count - 1]);
                        if (fine.Count < 3) return;
                        float whole = 0f;
                        for (int i = 1; i < fine.Count; i++) whole += Vector3.Distance(fine[i - 1], fine[i]);
                        // Slack it lies flat on the floor, in the air it stands on its edge.
                        bool slack = leash && r.Stretch < 0f;
                        for (int i = 0; i < lies.Length; i++)
                        {
                            Vector3 q = fine[Mathf.RoundToInt(i / (lies.Length - 1f) * (fine.Count - 1))];
                            lies[i] = slack ? 1f - Mathf.Clamp01((q.y - Kit.FloorUnder(q + Vector3.up * 0.1f, 0.6f).y - 0.06f) / 0.1f) : 0f;
                        }
                        float own = r.Rest > 0.1f && r.Length > r.Rest ? r.Rest / r.Length : 1f;   // (stretched, its pattern is too)
                        float wide = Mathf.Lerp(StoleWide * Mathf.Clamp(1.25f * Mathf.Sqrt(own), 0.8f, 1.25f), StoleCord * 2f, round) * 0.5f;
                        rows.Clear();
                        float s = 0f;
                        Vector3 side = Vector3.right;
                        for (int i = 0; i < fine.Count; i++)
                        {
                            if (i > 0) s += Vector3.Distance(fine[i - 1], fine[i]);
                            Vector3 along = (fine[Mathf.Min(i + 1, fine.Count - 1)] - fine[Mathf.Max(i - 1, 0)]).normalized, level = Vector3.Cross(Vector3.up, along);
                            if (level.sqrMagnitude > 0.02f) side = level.normalized;
                            Vector3 up = Vector3.Cross(along, side).normalized;
                            float at = s / Mathf.Max(0.01f, whole), k = at * (lies.Length - 1);
                            int j = Mathf.Min((int)k, lies.Length - 2);
                            float ends = Mathf.Clamp01(Mathf.Min(s, whole - s) / 0.3f), lie = Mathf.Lerp(lies[j], lies[j + 1], k - j) * ends;
                            float turn = lie * Mathf.PI * 0.5f + s * StoleWrung * Mathf.PI * 2f * round;
                            Vector3 across = up * Mathf.Cos(turn) + side * Mathf.Sin(turn);
                            // (thinner where it goes into a knot)
                            float half = wide;
                            rows.Add(new StoleRow { a = fine[i] + across * half, b = fine[i] - across * half, s = s * own });
                        }
                        drawn.Wrung(rows, round, leash);
                    }

                    // ---- an end

                    void End(StoleEnd e, in SkillRope.End end, Vector3 next, float more, ref Vector3 at)
                    {
                        e.turns.Clear();
                        if (end.kind == RopeEndKind.Hands)
                        {
                            // Through both hands and out; its broad end hangs from the rear one.
                            var b = end.piece;
                            if (b == null) return;
                            Vector3 rear = RearHand(b), l = b.bodies[(int)BodyId.HandL].position, other = b.bodies[(int)BodyId.HandR].position;
                            Vector3 front = (rear - l).sqrMagnitude < 1e-6f ? other : l, out0 = (rear - front).sqrMagnitude > 1e-5f ? (rear - front).normalized : -b.Facing;
                            line.Add(rear);
                            at = front;
                            Hang(e, rear, Vector3.up, (out0 + Vector3.down * 0.6f).normalized, Kit.FloorUnder(rear, 0.9f).y, Vector3.zero, rear);
                            return;
                        }
                        if (end.kind == RopeEndKind.Piece)
                        {
                            if (end.piece == null) return;
                            var h = StoleWrap(end.piece, next, 1f, tight, Mathf.Abs(more), ref e.turn0, d, e.turns);
                            at = h.startAt;
                            Hang(e, h.endAt, h.endAcross, (h.endWay * 0.8f - h.post * 0.45f).normalized, Kit.FloorUnder(end.piece.Hips.position, 0.6f).y, Vector3.zero, h.endAt);
                            return;
                        }
                        // A stake, driven in as it catches (three frames); it leans away from the pull.
                        if (e.stake == null)
                        {
                            e.stake = StakeProp(tie, "Bishop stole stake");
                            x.props.Add(e.stake);
                        }
                        e.driven += d;
                        float u = Mathf.Clamp01(e.driven / (StakeDriveFrames * Frame));
                        Vector3 way = Flat(next - at), out1 = end.on != null ? end.on.TransformDirection(end.localNormal) : end.normal, knot = at;
                        way = way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.forward;
                        out1 = end.peg ? Vector3.up : out1.sqrMagnitude > 1e-4f ? out1.normalized : Vector3.up;
                        Vector3 stem = (out1 * 5f - (end.peg ? way : Vector3.down) * 0.6f).normalized;
                        e.stake.t.SetPositionAndRotation(at - stem * tie + stem * (StakeDrive * (1f - u * u)), Quaternion.FromToRotation(Vector3.up, stem));
                        e.stake.Apply();
                        // Twice round it, and knotted: the broad end hangs down at the side away from the pull.
                        Vector3 toward = Vector3.ProjectOnPlane(next - at, stem);
                        toward = toward.sqrMagnitude > 1e-4f ? toward.normalized : Vector3.ProjectOnPlane(way, stem).normalized;
                        Vector3 right = Vector3.Cross(stem, toward), endAt = at, endWay = right;
                        const int Turned = 34;
                        for (int i = 0; i <= Turned; i++)
                        {
                            float q = i / (float)Turned, ang = q * Mathf.PI * 2f * 1.8f, out2 = StoleKnot + 0.012f * q;
                            Vector3 radial = toward * Mathf.Cos(ang) + right * Mathf.Sin(ang), mid = knot + radial * out2 + stem * (0.018f - 0.036f * q);
                            e.turns.Add(new StoleRow { a = mid + stem * 0.026f, b = mid - stem * 0.026f });
                            if (i == Turned) { endAt = mid; endWay = right * Mathf.Cos(ang) - toward * Mathf.Sin(ang); }
                        }
                        at = knot + toward * (StoleKnot * 0.8f);
                        Vector3 off = end.peg ? (endWay - way * 0.5f).normalized : (endWay + out1 * 0.6f).normalized;
                        Hang(e, endAt, stem, off, end.peg ? knot.y - tie : -1e4f, end.peg ? Vector3.zero : out1, knot - out1 * 0.03f);
                    }

                    // The broad end, hanging off a knot, a hand or his side; off the floor, off the wall it is on.
                    void Hang(StoleEnd e, Vector3 at, Vector3 across, Vector3 way, float floor, Vector3 wall, Vector3 wallAt)
                    {
                        var c = e.cloth;
                        int last = StoleEnd.Rows - 1;
                        float gathered = e.turns.Count > 0 ? 0.62f : 0.5f;
                        for (int i = 0; i <= last; i++)
                        {
                            float broad = Mathf.SmoothStep(0f, 1f, 1f - (last - i) / (float)StolePanel);
                            c.seg[i] = StoleEndSeg;
                            c.wide[i] = Mathf.Lerp(StoleWide * Mathf.Lerp(gathered, 1f, i / 3f), StoleEndWide, broad);
                        }
                        c.air = 0.98f;
                        c.Free();
                        if (!e.hung) for (int i = 0; i <= last; i++) c.Goal(i, at + way * (0.05f * Mathf.Min(i, 2)) + Vector3.down * (StoleEndSeg * Mathf.Max(0, i - 2)), across, 0f);
                        c.Goal(0, at, across, 1f);
                        c.Goal(1, at + way * StoleEndSeg, across, 0.6f);
                        if (!e.hung || (c.Mid(2) - at).sqrMagnitude > 4f)
                        {
                            e.hung = true;
                            c.Snap();
                        }
                        c.Step(d, q =>
                        {
                            if (q.y < floor + 0.012f && q.y > floor - 0.4f) q.y = floor + 0.012f;
                            if (wall != Vector3.zero)
                            {
                                float deep = Vector3.Dot(q - wallAt, wall);
                                if (deep < 0.012f) q += wall * (0.012f - deep);
                            }
                            return q;
                        });
                        rows.Clear();
                        float s = 0f;
                        for (int i = 0; i < e.turns.Count; i++)
                        {
                            if (i > 0) s += Vector3.Distance((e.turns[i].a + e.turns[i].b) * 0.5f, (e.turns[i - 1].a + e.turns[i - 1].b) * 0.5f);
                            var q = e.turns[i];
                            q.s = s;
                            rows.Add(q);
                        }
                        for (int i = e.turns.Count > 0 ? 1 : 0; i <= last; i++)
                        {
                            int before = Mathf.Max(i - 1, 0), after = Mathf.Min(i + 1, last), beyond = Mathf.Min(i + 2, last);
                            for (int j = 0; j < (i == last ? 1 : Sub); j++)
                            {
                                float q = j / (float)Sub;
                                rows.Add(new StoleRow { a = StoleRound(c.a[before], c.a[i], c.a[after], c.a[beyond], q), b = StoleRound(c.b[before], c.b[i], c.b[after], c.b[beyond], q), s = s + StoleEndSeg * (i + q) });
                            }
                        }
                        int end = rows.Count - 1, panel = StolePanel * Sub;
                        drawn.Strip(rows, 0, end - panel, 0);
                        drawn.Strip(rows, end - panel, end, 1);
                        drawn.Fringe(rows[end], ((rows[end].a + rows[end].b) - (rows[end - 2].a + rows[end - 2].b)).normalized, wave * 3f);
                    }
                };
                return fx;
            });
        }

        /// <summary>Between two points of four, rounded (Catmull-Rom).</summary>
        static Vector3 StoleRound(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            if (t <= 0f) return p1;
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }
    }
}
