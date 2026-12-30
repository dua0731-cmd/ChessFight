using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>What an end of a bishop's rope is on: the bishop's own hands, a piece's waist, or a place (a peg in the floor, a
    /// wall, a pillar, a moving part of the course).</summary>
    public enum RopeEndKind : byte { Hands = 0, Piece = 1, Point = 2 }

    /// <summary>
    /// The Pawn Rush bishop's rope as a real rope (R1235, the user 2026-12-30: "지금은 아마 코드가 투사체가 적에게 발사되고 적이 맞으면
    /// 그냥 적이랑 나 사이에 실이 하나 생성되는 느낌이라 자유롭게 사용할 수 있는 밧줄이 스킬로 있는 게 아니야"). It was one straight elastic
    /// line between the bishop's hands and an enemy's waist. Now it is a thing of its own with two ends, and between them it lies
    /// round whatever solid it meets:
    ///
    ///   기둥에 걸기        a pillar, a corner, a ledge that comes between bends it (<see cref="StepPath"/>); each end is pulled
    ///                    toward the next bend, not through the wall toward the other end
    ///   칭칭 감기          the bishop walking round the one on it winds it round his legs (<see cref="StepTurns"/>)
    ///   걸려 넘어지기       any other enemy who runs into it while it is taut - or is swept by it - falls over it
    ///                    (<see cref="StepTrips"/>); a jump goes over, the bishop's own team passes
    ///   반대쪽 끝 묶기      the bishop's end may be tied to a post, the floor or another enemy; then it stays by itself
    ///                    (<see cref="Tie"/>): a leash, two enemies on one rope, or a trip rope between two places
    ///
    /// The host moves and judges it; the other PCs draw a copy from the host's packets (<see cref="Remote"/>). Runs before the
    /// pieces' own step, so their pull (RagdollPawn.UpdateLassoDrag) goes by where the rope lies now.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public sealed class SkillRope : MonoBehaviour
    {
        public struct End
        {
            public RopeEndKind kind;
            public RagdollPawn piece;   // Hands, Piece
            public Vector3 point, normal;
            public Transform on;        // Point: a moving part it is tied to (its own frame: local)
            public Vector3 local, localNormal;
            public bool peg;            // Point: a wooden peg driven into the floor
        }

        /// <summary>A bend: where the rope lies on an edge, and the way out of the solid there.</summary>
        struct Bend
        {
            public Vector3 at, outward;
            public Collider on;
            public Transform frame;     // a moving part: the bend goes with it
            public Vector3 local, localOut;
        }

        static readonly List<SkillRope> live = new List<SkillRope>();
        public static IReadOnlyList<SkillRope> Live => live;
        static ushort nextNetId = 1;
        static readonly RaycastHit[] hits = new RaycastHit[32];

        /// <summary>Bends a rope keeps at most (a full turn round a thick column is nine).</summary>
        public const int MostBends = 12;
        /// <summary>How far off a solid the rope's middle lies (m).</summary>
        const float Skin = 0.03f;

        public ushort NetId { get; private set; }
        public bool Remote { get; private set; }
        public RagdollPawn Owner { get; private set; }
        public int Team { get; private set; }

        End a, b;   // a: the bishop's end; b: the end that was thrown
        readonly List<Bend> bends = new List<Bend>();
        readonly List<Vector3> path = new List<Vector3>(), was = new List<Vector3>();
        Vector3 wasA, wasB;
        bool placed;

        /// <summary>How long it is now (m). Held, the bishop's wheel sets it; tied, as long as when it was tied.</summary>
        public float Rest;
        /// <summary>It is tied at both ends and nobody holds it any more.</summary>
        public bool Tied { get; private set; }
        public float Age { get; private set; }
        /// <summary>Tied: seconds until it comes loose.</summary>
        public float Left { get; private set; }
        public int Trips { get; private set; }
        /// <summary>How many times it is wound round the legs of the piece at its far end, signed (+: the bishop went round him the way the
        /// clock's hands go, seen from above).</summary>
        public float Turns;
        /// <summary>For the look: when and where along it something last ran into it.</summary>
        public float TwangAt { get; private set; } = -10f;
        public Vector3 TwangPoint { get; private set; }
        public Vector3 TwangWay { get; private set; }

        public End A => a;
        public End B => b;
        public int Bends => bends.Count;
        /// <summary>From the bishop's end to the thrown end, by way of its bends.</summary>
        public IReadOnlyList<Vector3> Path => path;
        /// <summary>How far it is along it from end to end (m).</summary>
        public float Length
        {
            get
            {
                float sum = 0f;
                for (int i = 1; i < path.Count; i++) sum += Vector3.Distance(path[i - 1], path[i]);
                return sum;
            }
        }
        /// <summary>Past its length by this much (m); under zero it is slack.</summary>
        public float Stretch => Length - Rest;

        public Vector3 PointA => At(a);
        public Vector3 PointB => At(b);

        static Vector3 At(in End e)
        {
            if (e.kind == RopeEndKind.Hands) return e.piece != null ? e.piece.LassoHands : e.point;
            if (e.kind == RopeEndKind.Piece) return e.piece != null ? e.piece.LassoBelly : e.point;
            return e.on != null ? e.on.TransformPoint(e.local) : e.point;
        }

        /// <summary>The next point of the rope seen from a piece on it: its last bend, or the other end.</summary>
        public Vector3 NextFrom(RagdollPawn p)
        {
            if (path.Count < 2) return p == a.piece ? At(b) : At(a);
            return p == a.piece ? path[1] : path[path.Count - 2];
        }

        /// <summary>The way out of the solid the rope is bent round next to a piece on it (level; none: zero).</summary>
        public Vector3 CornerOut(RagdollPawn p)
        {
            if (bends.Count == 0) return Vector3.zero;
            Vector3 way = (p == a.piece ? bends[0] : bends[bends.Count - 1]).outward;
            way.y = 0f;
            return way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.zero;
        }

        public bool Holds(RagdollPawn p) => p != null && (p == a.piece || p == b.piece);

        /// <summary>The tied rope a piece is on (a leash, or two on one rope), or null.</summary>
        public static SkillRope TiedOn(RagdollPawn p)
        {
            foreach (var r in live)
                if (r != null && r.Tied && ((r.a.kind == RopeEndKind.Piece && r.a.piece == p) || (r.b.kind == RopeEndKind.Piece && r.b.piece == p))) return r;
            return null;
        }

        // ---------------------------------------------------------------- made, tied, gone

        /// <summary>The bishop's rope has caught: <paramref name="far"/> is what it caught on, the near end is in its hands.</summary>
        public static SkillRope Hold(RagdollPawn bishop, End far, float rest)
        {
            var go = new GameObject($"{bishop.DisplayName} 밧줄");
            var r = go.AddComponent<SkillRope>();
            r.Owner = bishop;
            r.Team = bishop.Team;
            r.NetId = nextNetId;
            nextNetId = (ushort)(nextNetId == ushort.MaxValue ? 1 : nextNetId + 1);
            r.a = new End { kind = RopeEndKind.Hands, piece = bishop };
            r.b = far;
            r.Rest = rest;
            live.Add(r);
            r.StepPath();
            return r;
        }

        public static End On(RagdollPawn piece) => new End { kind = RopeEndKind.Piece, piece = piece };

        public static End On(Vector3 at, Vector3 normal, Collider on, bool peg)
        {
            var e = new End { kind = RopeEndKind.Point, point = at, normal = normal, peg = peg };
            // On something that moves it goes along (a kinematic part of the course).
            var rb = on != null ? on.attachedRigidbody : null;
            if (rb != null)
            {
                e.on = rb.transform;
                e.local = e.on.InverseTransformPoint(at);
                e.localNormal = e.on.InverseTransformDirection(normal);
            }
            return e;
        }

        /// <summary>The bishop ties its own end to <paramref name="near"/> and lets go: the rope stays there by itself for
        /// <paramref name="seconds"/>. One a bishop: an older one of its own comes loose.</summary>
        public void Tie(End near, float seconds)
        {
            for (int i = live.Count - 1; i >= 0; i--)
                if (live[i] != null && live[i] != this && live[i].Tied && live[i].Owner == Owner) live[i].Loosen();
            a = near;
            Tied = true;
            Left = seconds;
            Trips = 0;
            wasA = At(a);
            placed = false;   // (its end jumps from the hands to there: no corner is caught on the way)
            StepPath();
            Rest = Length;
        }

        /// <summary>Moves a hooked end (the loop sliding down a pillar to the floor).</summary>
        public void MoveFar(Vector3 at)
        {
            if (b.kind != RopeEndKind.Point) return;
            b.point = at;
            if (b.on != null) b.local = b.on.InverseTransformPoint(at);
        }

        /// <summary>It comes loose and is gone (every PC sees it fall away).</summary>
        public void Loosen()
        {
            if (!Remote && Owner != null)
                RagdollPawn.RaiseSkillFx(new SkillFxEvent { kind = SkillFxKind.RopeLoose, by = Owner, at = path.Count > 0 ? path[path.Count / 2] : At(b), dir = Vector3.up });
            Drop();
        }

        /// <summary>Gone without a word (the bishop has taken it back in).</summary>
        public void Drop()
        {
            live.Remove(this);
            Destroy(gameObject);
        }

        void OnDestroy() => live.Remove(this);

        /// <summary>A piece is taken away (a respawn, a strongman's hands, a snowball): no tied rope stays on it.</summary>
        public static void LetGoOf(RagdollPawn p)
        {
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var r = live[i];
                if (r != null && !r.Remote && r.Tied && ((r.a.kind == RopeEndKind.Piece && r.a.piece == p) || (r.b.kind == RopeEndKind.Piece && r.b.piece == p))) r.Loosen();
            }
        }

        // ---------------------------------------------------------------- its step (the host's)

        void FixedUpdate()
        {
            if (Remote) return;
            float dt = Time.fixedDeltaTime;
            if (!Tied && (Owner == null || !Owner.HoldsRope(this)))
            {
                Drop();
                return;
            }
            if (Gone(a) || Gone(b))
            {
                if (Tied) Loosen();
                return;   // (held: the bishop's own step lets go)
            }
            Age += dt;
            if (Tied)
            {
                Left -= dt;
                if (Left <= 0f || Owner == null) { Loosen(); return; }
                if (TiedFalls(a) || TiedFalls(b)) { Loosen(); return; }
            }
            StepPath();
            StepTurns();
            StepTrips(dt);
            if (Tied && Trips >= Numbers.ropeTrips && Time.time - TwangAt > 0.6f) Loosen();
        }

        PawnRushSkillParams Numbers => Owner != null && Owner.PawnRushSkills != null ? Owner.PawnRushSkills : fallback ?? (fallback = new PawnRushSkillParams());
        static PawnRushSkillParams fallback;

        static bool Gone(in End e) => e.kind != RopeEndKind.Point && (e.piece == null || !e.piece.isActiveAndEnabled || (e.kind == RopeEndKind.Piece && !e.piece.RopeStaysOn));

        /// <summary>A piece on a tied rope that falls into a drop slips out of it (never left hanging there); one that is tied to another
        /// piece takes it along (<see cref="PullOn"/>).</summary>
        bool TiedFalls(in End e)
        {
            if (e.kind != RopeEndKind.Piece) return false;
            bool pair = a.kind == RopeEndKind.Piece && b.kind == RopeEndKind.Piece;
            return !pair && e.piece.RopeFalling(Numbers.bishopRopeDrop);
        }

        // ---------------------------------------------------------------- round the corners

        void StepPath()
        {
            Vector3 pa = At(a), pb = At(b);
            for (int i = bends.Count - 1; i >= 0; i--)
            {
                var c = bends[i];
                if (c.on == null || !c.on.enabled || !c.on.gameObject.activeInHierarchy) { bends.RemoveAt(i); continue; }
                if (c.frame == null) continue;
                c.at = c.frame.TransformPoint(c.local);
                c.outward = c.frame.TransformDirection(c.localOut);
                bends[i] = c;
            }
            // Off again: a bend whose two pulls no longer press it onto its edge, with the way past it clear.
            for (int k = 0; k < 4 && bends.Count > 0; k++)
            {
                bool off = false;
                if (LiesOff(pa, 0, bends.Count > 1 ? bends[1].at : pb)) { bends.RemoveAt(0); off = true; }
                if (bends.Count > 0 && LiesOff(bends.Count > 1 ? bends[bends.Count - 2].at : pa, bends.Count - 1, pb)) { bends.RemoveAt(bends.Count - 1); off = true; }
                if (!off) break;
            }
            // Round the next one: something solid has come between an end and its neighbour.
            for (int k = 0; k < 3 && bends.Count < MostBends; k++)
            {
                Vector3 n = bends.Count > 0 ? bends[bends.Count - 1].at : pa;
                if (!Cut(n, pb, out _) || !Catch(bends.Count, bends.Count > 0 ? n : wasA, wasB, n, pb)) break;
            }
            for (int k = 0; k < 3 && bends.Count > 0 && bends.Count < MostBends; k++)
            {
                Vector3 n = bends[0].at;
                if (!Cut(n, pa, out _) || !Catch(0, n, wasA, n, pa)) break;
            }
            wasA = pa;
            wasB = pb;
            placed = true;
            was.Clear();
            was.AddRange(path);
            path.Clear();
            path.Add(pa);
            foreach (var c in bends) path.Add(c.at);
            path.Add(pb);
        }

        bool LiesOff(Vector3 before, int i, Vector3 after)
        {
            var c = bends[i];
            Vector3 x = before - c.at, y = after - c.at;
            if (x.sqrMagnitude < 1e-4f || y.sqrMagnitude < 1e-4f) return !Cut(before, after, out _);
            if (Vector3.Dot(x.normalized + y.normalized, c.outward) < -0.002f) return false;
            return !Cut(before, after, out _);
        }

        bool Solid(Collider c)
        {
            if (c == null || RagdollPawn.ColliderOwner.ContainsKey(c)) return false;
            var rb = c.attachedRigidbody;
            if (rb != null && !rb.isKinematic) return false;
            return Owner == null || !Owner.PassesThrough(c);
        }

        /// <summary>Something solid between two points of the rope (a hand's breadth at each left out: they lie on something themselves).</summary>
        bool Cut(Vector3 p, Vector3 q, out RaycastHit hit)
        {
            hit = default;
            Vector3 d = q - p;
            float m = d.magnitude;
            const float gap = 0.03f;
            if (m < gap * 2f + 0.02f) return false;
            d /= m;
            int n = Physics.RaycastNonAlloc(p + d * gap, d, hits, m - gap * 2f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].distance >= best || !Solid(hits[i].collider)) continue;
                best = hits[i].distance;
                hit = hits[i];
                found = true;
            }
            return found;
        }

        /// <summary>The edge the rope has just come against, as a new bend at <paramref name="index"/>: between the last line that was clear
        /// (<paramref name="s0"/> to <paramref name="t0"/>) and the one now cut, the first that is cut goes only just through the
        /// corner; the two faces it goes in and out by meet at the edge.</summary>
        bool Catch(int index, Vector3 s0, Vector3 t0, Vector3 s1, Vector3 t1)
        {
            Vector3 s = s1, t = t1;
            if (placed && !Cut(s0, t0, out _))
            {
                float lo = 0f, hi = 1f;
                for (int i = 0; i < 7; i++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (Cut(Vector3.Lerp(s0, s1, mid), Vector3.Lerp(t0, t1, mid), out _)) hi = mid; else lo = mid;
                }
                s = Vector3.Lerp(s0, s1, hi);
                t = Vector3.Lerp(t0, t1, hi);
            }
            if (!Cut(s, t, out var one) || !Cut(t, s, out var two)) return false;
            Vector3 n1 = one.normal, n2 = two.normal, middle = (one.point + two.point) * 0.5f;
            float c = Vector3.Dot(n1, n2);
            Vector3 at, outward;
            if (c > 0.98f)
            {
                outward = n1;   // a bump grazed
                at = middle + n1 * Skin;
            }
            else if (c < -0.94f) return false;   // straight through a wall: no edge near
            else
            {
                float e1 = Vector3.Dot(n1, one.point - middle) + Skin, e2 = Vector3.Dot(n2, two.point - middle) + Skin, det = 1f - c * c;
                Vector3 off = n1 * ((e1 - c * e2) / det) + n2 * ((e2 - c * e1) / det);
                outward = (n1 + n2).normalized;
                at = middle + (off.magnitude < 0.6f ? off : outward * 0.06f);
            }
            // Two bends on top of each other are one.
            foreach (var o in bends) if ((o.at - at).sqrMagnitude < 0.05f * 0.05f) return false;
            var bend = new Bend { at = at, outward = outward, on = one.collider };
            var rb = one.collider.attachedRigidbody;
            if (rb != null)
            {
                bend.frame = rb.transform;
                bend.local = bend.frame.InverseTransformPoint(at);
                bend.localOut = bend.frame.InverseTransformDirection(outward);
            }
            bends.Insert(index, bend);
            return true;
        }

        // ---------------------------------------------------------------- round his legs

        Vector3 turnFrom, turnNext;
        bool turnSet;

        /// <summary>Only the bishop's own way round him counts (the piece held still for the step): a piece running about does not wind itself
        /// up. Round a pillar in between it does not wind either.</summary>
        void StepTurns()
        {
            var on = b.kind == RopeEndKind.Piece ? b.piece : null;
            if (on == null || a.kind != RopeEndKind.Hands || bends.Count > 0)
            {
                turnSet = false;
                return;
            }
            Vector3 next = a.piece.Hips.position, at = on.Hips.position;
            if (turnSet)
            {
                Vector3 from = Flat(turnNext - turnFrom), to = Flat(next - turnFrom);
                if (from.sqrMagnitude > 0.04f && to.sqrMagnitude > 0.04f)
                {
                    float by = Vector3.SignedAngle(from, to, Vector3.up);
                    if (Mathf.Abs(by) < 60f) Turns += by / 360f;
                }
            }
            turnFrom = at;
            turnNext = next;
            turnSet = true;
        }

        // ---------------------------------------------------------------- whoever runs into it

        readonly Dictionary<RagdollPawn, Vector3> seen = new Dictionary<RagdollPawn, Vector3>();
        readonly Dictionary<RagdollPawn, float> restUntil = new Dictionary<RagdollPawn, float>();

        void StepTrips(float dt)
        {
            bool taut = Tied ? Stretch > -0.3f : Owner.RopeTaut;
            bool same = was.Count == path.Count;
            foreach (var p in RagdollPawn.All)
            {
                if (p == null) continue;
                Vector3 now = p.Hips.position;
                bool before = seen.TryGetValue(p, out var last);
                seen[p] = now;
                if (!before || !taut || !same || Holds(p) || !Teams.AreEnemies(Team, p.Team) || !p.RopeTrippable) continue;
                if (restUntil.TryGetValue(p, out float until) && Time.time < until) continue;
                for (int i = 1; i < path.Count; i++)
                {
                    float side0 = Side(was[i - 1], was[i], last, out _), side1 = Side(path[i - 1], path[i], now, out float along);
                    if (along <= 0f || along >= 1f) continue;
                    // His shins are at it a hand's breadth before his middle is.
                    const float lead = 0.12f;
                    if (Mathf.Abs(side0) <= lead || (Mathf.Abs(side1) > lead && side0 * side1 > 0f)) continue;
                    if (Mathf.Abs(side1 - side0) / Mathf.Max(1e-4f, dt) < Numbers.ropeTripSpeed) continue;
                    Vector3 at = Vector3.Lerp(path[i - 1], path[i], along);
                    float over = at.y - p.FeetPoint.y;
                    if (over < 0.05f || at.y > p.bodies[(int)BodyId.Head].position.y + 0.2f) continue;   // jumped over it, or passed under
                    Vector3 way = Vector3.Cross(Vector3.up, Flat(path[i] - path[i - 1])).normalized * -Mathf.Sign(side0);
                    restUntil[p] = Time.time + 1.6f;
                    TwangAt = Time.time;
                    TwangPoint = at;
                    TwangWay = way;
                    if (Owner != null && Owner.RopeTrips(p, way, at, over)) Trips++;
                    break;
                }
            }
        }

        /// <summary>How far <paramref name="p"/> is to the side of the line over the floor (signed), and where along it (0..1).</summary>
        static float Side(Vector3 from, Vector3 to, Vector3 p, out float along)
        {
            float dx = to.x - from.x, dz = to.z - from.z, m = dx * dx + dz * dz;
            along = -1f;
            if (m < 1e-4f) return 0f;
            float px = p.x - from.x, pz = p.z - from.z;
            along = (px * dx + pz * dz) / m;
            return (px * dz - pz * dx) / Mathf.Sqrt(m);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // ---------------------------------------------------------------- what it does to a piece tied to it

        /// <summary>A tied rope's pull on a piece at its end (m/s): none while it is slack; past its length toward the next point of the rope,
        /// at least as fast as the piece runs away (<paramref name="firm"/>: it goes no further).</summary>
        public Vector3 PullOn(RagdollPawn p, PawnRushSkillParams s, out bool firm)
        {
            firm = false;
            if (!Tied || !Holds(p)) return Vector3.zero;
            float over = Stretch;
            if (over <= 0f) return Vector3.zero;
            Vector3 way = NextFrom(p) - p.LassoBelly;
            float d = way.magnitude;
            if (d < 1e-3f) return Vector3.zero;
            way /= d;
            float away = -Vector3.Dot(p.Hips.linearVelocity, way);
            var other = p == a.piece ? b : a;
            bool pair = other.kind == RopeEndKind.Piece;
            // Two on one rope: each gives half, and one that falls takes the other along.
            if (pair && p.RopeFalling(s.bishopRopeDrop)) return Vector3.zero;
            firm = true;
            float pull = Mathf.Min(s.bishopRopeStiffness * over, s.bishopRopePull);
            if (!pair) return way * Mathf.Max(pull, Mathf.Max(0f, away) + over * 6f);
            float drawn = other.piece != null ? Mathf.Max(0f, -Vector3.Dot(other.piece.Hips.linearVelocity, (NextFrom(other.piece) - other.piece.LassoBelly).normalized)) : 0f;
            return way * Mathf.Max(pull * 0.6f, (Mathf.Max(0f, away) + drawn) * 0.5f + over * 4f);
        }

        // ---------------------------------------------------------------- online: the others' copies

        public static SkillRope SpawnRemote(ushort id, RagdollPawn owner)
        {
            var go = new GameObject($"{(owner != null ? owner.DisplayName : "?")} 밧줄 (방장)");
            var r = go.AddComponent<SkillRope>();
            r.Remote = true;
            r.NetId = id;
            r.Owner = owner;
            r.Team = owner != null ? owner.Team : Teams.None;
            live.Add(r);
            return r;
        }

        /// <summary>The host's rope as its packet has it: the ends (a piece's end follows the piece as this PC draws it) and the bends between.</summary>
        public void Show(End near, End far, IReadOnlyList<Vector3> between, float rest, float turns, bool tied, float left)
        {
            a = near;
            b = far;
            Rest = rest;
            Turns = turns;
            Tied = tied;
            Left = left;
            bends.Clear();
            for (int i = 0; i < between.Count; i++) bends.Add(new Bend { at = between[i], outward = Vector3.up });
        }

        /// <summary>A copy's way from end to end this frame (its pieces move between the host's packets).</summary>
        public void Lay()
        {
            if (!Remote) return;
            path.Clear();
            path.Add(At(a));
            foreach (var c in bends) path.Add(c.at);
            path.Add(At(b));
        }

        public void Twang(Vector3 at, Vector3 way)
        {
            TwangAt = Time.time;
            TwangPoint = at;
            TwangWay = way;
        }

        /// <summary>This PC became the host: a tied copy is the rope from now on; one that was held falls (its bishop's skill is called off).</summary>
        public void Adopt()
        {
            if (!Remote) return;
            if (!Tied) { Drop(); return; }
            Remote = false;
            placed = false;
            bends.Clear();
            StepPath();
        }

        /// <summary>This PC stopped hosting: its ropes are drawn from the new host's packets.</summary>
        public void Yield() => Remote = true;

        public static void ReserveIds(ushort upTo)
        {
            if (upTo >= nextNetId && upTo < ushort.MaxValue) nextNetId = (ushort)(upTo + 1);
        }
    }
}
