using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>A way through the course, measured: where a metre of it is, and which metre is the nearest to a place.</summary>
    sealed class WayLine
    {
        readonly IReadOnlyList<Vector3> points;
        readonly float[] along;
        static readonly WayLine[] known = new WayLine[2];

        public float Length => along[along.Length - 1];

        WayLine(IReadOnlyList<Vector3> points)
        {
            this.points = points;
            along = new float[points.Count];
            for (int i = 1; i < along.Length; i++) along[i] = along[i - 1] + Vector3.Distance(points[i - 1], points[i]);
        }

        /// <summary>A team's way through the whole round (LateHelp.Way). Null: not known.</summary>
        public static WayLine Of(int team)
        {
            var p = LateHelp.Way?.Invoke(team);
            if (p == null || p.Count < 2) return null;
            int i = team == Teams.Black ? 1 : 0;
            if (known[i] == null || !ReferenceEquals(known[i].points, p)) known[i] = new WayLine(p);
            return known[i];
        }

        public Vector3 At(float metre)
        {
            metre = Mathf.Clamp(metre, 0f, Length);
            int lo = 1, hi = along.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (along[mid] < metre) lo = mid + 1; else hi = mid;
            }
            float len = along[lo] - along[lo - 1];
            return Vector3.Lerp(points[lo - 1], points[lo], len > 1e-4f ? (metre - along[lo - 1]) / len : 1f);
        }

        /// <summary>The flat direction the way goes at a metre of it (where it goes straight up: the one after that).</summary>
        public Vector3 Toward(float metre, Vector3 otherwise)
        {
            Vector3 from = At(metre - 0.5f);
            for (float far = 1f; far < 9f; far += 1f)
            {
                Vector3 d = At(metre - 0.5f + far) - from;
                d.y = 0f;
                if (d.sqrMagnitude > 0.2f) return d.normalized;
            }
            return otherwise;
        }

        /// <summary>The nearest metre of it; how high it is counts double (another floor is farther away than it looks).</summary>
        public float Nearest(Vector3 place, out Vector3 on)
        {
            float best = float.MaxValue, at = 0f;
            on = points[0];
            var tall = new Vector3(1f, 2f, 1f);
            Vector3 p = Vector3.Scale(place, tall);
            for (int i = 1; i < along.Length; i++)
            {
                Vector3 a = Vector3.Scale(points[i - 1], tall), ab = Vector3.Scale(points[i], tall) - a;
                float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f, d = (a + ab * t - p).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                at = Mathf.Lerp(along[i - 1], along[i], t);
                on = Vector3.Lerp(points[i - 1], points[i], t);
            }
            return at;
        }
    }

    /// <summary>
    /// R1259 (dy, 2026-12-31: "엄청 센 버프", "묵직하게 빠르게"): how the pawn on the 7th rank rushes home. Speed alone does not bring one home that is
    /// far behind: over whole last courses, bots three times as fast took 40 to 90 s for 200 m - movers, gaps and falls cost the time, not the
    /// running - and a match may be over twenty seconds after the first one is in. So as long as its player pushes forward it is carried along
    /// the way of the course (LateHelp.Way): through whatever stands or swings there, over gaps as over the floor, enemies flying aside
    /// (SeventhRam). It is steered to the left and right of the way, it can hop, and it stops where it is let go, on its own feet again. The
    /// camera turns with the way. This is the PC that simulates it; every other sees the body that comes over the wire.
    /// </summary>
    public partial class RagdollPawn
    {
        bool rushing, rushJumpKey;
        WayLine rushWay;
        Vector3 rushMove, rushPos, rushVel;
        float rushAt, rushSide, rushSpeed, rushFloor, rushHop, rushUp, rushGait, rushThudAt, rushWait;
        readonly HashSet<Collider> rushMet = new HashSet<Collider>();
        static readonly Collider[] rushNear = new Collider[24];

        /// <summary>Before the run (PreSkills): while it rushes the keys are the rush's.</summary>
        void RushKeys()
        {
            if (!rushing) return;
            rushMove = Vector3.ClampMagnitude(Flat(input.move), 1f);
            rushJumpKey |= input.jump;
            input.move = Vector3.zero;
            input.jump = input.sprint = input.shove = input.shoveHeld = input.grab = false;
            input.ability = input.ability2 = input.ability3 = false;
            skillPressed = skillConfirm = skillCancel = false;
            for (int i = 0; i < slotKeys.Length; i++) slotKeys[i] = false;
        }

        /// <summary>Every physics step on the 7th rank (SeventhStep).</summary>
        void RushStep(float dt)
        {
            if (rushing && (!SeventhNow || Flat(bodies[0].position - rushPos).sqrMagnitude > 16f)) RushEnds();   // (put somewhere else: a respawn)
            if (!SeventhNow) return;
            if (!rushing && !RushBegins()) return;

            Vector3 along = rushWay.Toward(rushAt + 1f, facing);
            bool ahead = rushMove.sqrMagnitude > 0.04f && Vector3.Dot(rushMove.normalized, along) > -0.35f;
            float top = SprintTop(P) * latePace;
            // Its weight: off at once with half of it, then more and more.
            // Let go: it stops where it can stand; inside something, or over a gap, it goes on to the end of that.
            bool room = !ahead && RushRoom();
            rushSpeed = Mathf.MoveTowards(rushSpeed, ahead ? top * Mathf.Lerp(0.5f, 1f, seventhRun) : room ? 0f : 0.7f * top,
                                          (ahead ? GiantFeel.RushAccel : GiantFeel.RushStop) * dt);
            if (room && rushSpeed < 1.5f) { RushEnds(); return; }
            rushAt += rushSpeed * dt;
            if (rushAt >= rushWay.Length - 0.1f) { RushEnds(); return; }

            // To the side of the way its player wants; the corners rounded.
            Vector3 right = Vector3.Cross(Vector3.up, along);
            float side = ahead ? Vector3.Dot(rushMove, right) : 0f;
            if (Mathf.Abs(rushSide) > GiantFeel.RushWide)   // (it set out from an aisle, or the edge of a hall: in to the way)
                rushSide = Mathf.MoveTowards(rushSide, Mathf.Sign(rushSide) * GiantFeel.RushWide, GiantFeel.RushIn * dt);
            else if (Mathf.Abs(side) < 0.3f) rushSide = Mathf.MoveTowards(rushSide, 0f, 1.2f * dt);
            else rushSide = Mathf.Clamp(rushSide + side * GiantFeel.RushAside * dt, -GiantFeel.RushWide, GiantFeel.RushWide);
            Vector3 on = rushWay.At(rushAt), want = on + right * rushSide, was = rushPos;
            float k = 1f - Mathf.Exp(-10f * dt);
            rushPos = new Vector3(Mathf.Lerp(rushPos.x, want.x, k), 0f, Mathf.Lerp(rushPos.z, want.z, k));

            // Over the floor there is, a step or a low wall too; over a gap as high as the way goes.
            float floor = RushFloor(rushPos, on.y), high = rushFloor;
            rushFloor = Mathf.MoveTowards(Mathf.Lerp(rushFloor, floor, 1f - Mathf.Exp(-12f * dt)), floor, 1.5f * dt);
            if (rushJumpKey && rushHop <= 0f) rushUp = GiantFeel.RushHop;
            rushJumpKey = false;
            if (rushUp != 0f || rushHop > 0f)
            {
                rushHop += rushUp * dt;
                rushUp -= 14f * dt;
                if (rushHop <= 0f) { rushHop = rushUp = 0f; RushThud(); }
            }

            rushVel = new Vector3((rushPos.x - was.x) / dt, (rushFloor - high) / dt + rushUp, (rushPos.z - was.z) / dt);
            rushGait += Mathf.Clamp(rushSpeed / 1.15f, 3f, 11f) * Mathf.PI * dt;
            facing = FlatDir(Vector3.Slerp(facing, Flat(rushVel).sqrMagnitude > 1f ? FlatDir(rushVel) : along, 1f - Mathf.Exp(-14f * dt)));
            FaceHoldRate = 0f;
            float run = Mathf.Clamp01(rushSpeed / 8f);
            Vector3 hips = new Vector3(rushPos.x, rushFloor + standHeight + rushHop + 0.05f * run * Mathf.Abs(Mathf.Sin(rushGait)), rushPos.z);
            if (State == PawnState.Ragdoll) StandUp();
            Fly(hips, rushVel, 15f * run, Vector3.Cross(Vector3.up, facing), 24f);
            RushMeets();
        }

        bool RushBegins()
        {
            if (Time.time < rushWait || GiantNow || flight || Floating || Flat(input.move).sqrMagnitude < 0.09f) return false;
            var way = WayLine.Of(team);
            if (way == null) return false;
            float at = way.Nearest(FeetPoint, out Vector3 on);
            Vector3 off = FeetPoint - on, along = way.Toward(at + 1f, Vector3.zero);
            if (Flat(off).sqrMagnitude > GiantFeel.RushNear * GiantFeel.RushNear || Mathf.Abs(off.y) > GiantFeel.RushHigh || at > way.Length - 1f) return false;
            if (along == Vector3.zero || Vector3.Dot(Flat(input.move).normalized, along) < 0.2f) return false;
            rushing = true;
            rushWay = way;
            rushAt = at;
            rushSide = Vector3.Dot(off, Vector3.Cross(Vector3.up, along));
            rushMove = Vector3.ClampMagnitude(Flat(input.move), 1f);
            rushPos = Flat(bodies[0].position);
            rushFloor = Mathf.Max(FeetPoint.y, bodies[0].position.y - standHeight - 0.4f);
            rushSpeed = Mathf.Max(2f, Vector3.Dot(ComVelocity(), along));
            rushHop = rushUp = 0f;
            rushJumpKey = false;
            rushMet.Clear();
            ClearActions();
            foreach (var rb in bodies) rb.detectCollisions = false;   // (nothing stops it: whom it meets it finds itself)
            return true;
        }

        /// <summary>A bot on the 7th rank runs home and does nothing else: its own plans reckon with its own speed (it turned back for every
        /// place it had run past).</summary>
        public bool RunHome(ref PawnInput keys)
        {
            var way = SeventhNow ? WayLine.Of(team) : null;
            if (way == null) return false;
            float at = way.Nearest(FeetPoint, out Vector3 on);
            Vector3 off = Flat(on - FeetPoint), to = off.magnitude > GiantFeel.RushNear - 2f ? off.normalized : way.Toward((rushing ? rushAt : at) + 1f, facing);
            keys = new PawnInput { move = to, aim = to, sprint = true };
            return true;
        }

        void RushEnds()
        {
            if (!rushing) return;
            rushing = false;
            rushWait = Time.time + 0.2f;
            foreach (var rb in bodies) if (rb != null) rb.detectCollisions = true;
            EndFlight(Vector3.ClampMagnitude(rushVel, 9f));
        }

        /// <summary>The highest floor from a high step over the way to a little under it (what is higher it goes through); none: the way itself.</summary>
        float RushFloor(Vector3 at, float way)
        {
            float best = float.NegativeInfinity;
            int n = Physics.RaycastNonAlloc(new Vector3(at.x, way + 0.85f, at.z), Vector3.down, giantHits, 1.9f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (giantHits[i].normal.y > 0.35f && giantHits[i].point.y > best && GiantSolid(giantHits[i].collider)) best = giantHits[i].point.y;
            return float.IsNegativeInfinity(best) ? way : best;
        }

        /// <summary>Here it can stand on its own feet: a floor under it, nothing in it.</summary>
        bool RushRoom()
        {
            if (rushHop > 0f) return false;
            Vector3 feet = new Vector3(rushPos.x, rushFloor, rushPos.z);
            bool floor = false;
            int n = Physics.RaycastNonAlloc(feet + Vector3.up * 0.5f, Vector3.down, giantHits, 0.9f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n && !floor; i++) floor = giantHits[i].normal.y > 0.5f && GiantSolid(giantHits[i].collider);
            return floor && RushTouches(feet, false) == 0;
        }

        /// <summary>The solid things its body is in; with <paramref name="fresh"/> only those it was not in before.</summary>
        int RushTouches(Vector3 feet, bool fresh)
        {
            int n = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * 0.42f, feet + Vector3.up * 0.82f, 0.2f, rushNear, ~0, QueryTriggerInteraction.Collide), count = 0;
            for (int i = 0; i < n; i++)
            {
                var c = rushNear[i];
                if (c.isTrigger)
                {
                    // (its bodies touch nothing now: the course's checkpoints are told by hand)
                    if (fresh && rushMet.Add(c) && c.TryGetComponent(out Checkpoint spot)) Checkpoint.Report(GetComponentInParent<ICharacterDriver>(), spot);
                    continue;
                }
                if (!GiantSolid(c) && !LateHelp.IsBreakable(c)) continue;
                if (!fresh || rushMet.Add(c)) count++;
            }
            return count;
        }

        void RushMeets()
        {
            if (RushTouches(new Vector3(rushPos.x, rushFloor + rushHop, rushPos.z), true) > 0) RushThud();
        }

        /// <summary>It went through something, or came down on the floor: heard and felt.</summary>
        void RushThud()
        {
            if (Time.time < rushThudAt || rushSpeed < 4f) return;
            rushThudAt = Time.time + 0.3f;
            Fx(SkillFxKind.GiantPawn, this, Chest, facing, SeventhThuds, rushSpeed);
        }

        /// <summary>Legs and arms at a run, whatever is under them; over the 7th rank's lean (GiantPose).</summary>
        void RushPose(ref Quaternion armL, ref Quaternion armR, ref Quaternion chest, ref Quaternion head,
                      ref Quaternion thighL, ref Quaternion thighR, ref Quaternion footL, ref Quaternion footR)
        {
            if (!rushing || State == PawnState.Ragdoll) return;
            float sin = Mathf.Sin(rushGait), n = Mathf.Clamp01(rushSpeed / 9f), a = Mathf.Lerp(22f, 58f, n), up = Mathf.Clamp01(rushHop / 0.35f);
            thighL = Quaternion.Euler(Mathf.Lerp(-a * sin - 8f, -58f, up), 0f, 0f);
            thighR = Quaternion.Euler(Mathf.Lerp(a * sin - 8f, 10f, up), 0f, 0f);
            footL = Quaternion.Euler(0.5f * a * sin, 0f, 0f);
            footR = Quaternion.Euler(-0.5f * a * sin, 0f, 0f);
            chest = Quaternion.Euler(20f * n, -11f * n * sin, 0f);
            head = Quaternion.Euler(-13f * n, 7f * n * sin, 0f);
            float swing = 0.95f * n * sin;
            armL = Quaternion.FromToRotation(Vector3.left, new Vector3(-0.6f, Mathf.Lerp(-0.45f, 0.5f, up), -swing + 0.1f).normalized);
            armR = Quaternion.FromToRotation(Vector3.right, new Vector3(0.6f, Mathf.Lerp(-0.45f, 0.5f, up), swing + 0.1f).normalized);
        }

        /// <summary>Every PC: a floor under its feet, however it is carried (a rush runs on over a gap).</summary>
        public bool RushOverFloor
        {
            get
            {
                if (bodies == null || bodies.Length == 0 || bodies[0] == null) return false;
                int n = Physics.RaycastNonAlloc(bodies[0].position + Vector3.up * 0.2f, Vector3.down, giantHits, standHeight + 0.5f, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++) if (giantHits[i].normal.y > 0.35f && GiantSolid(giantHits[i].collider)) return true;
                return false;
            }
        }

        // ---------------------------------------------------------------- its own player's camera (every PC)

        static RagdollPawn steered;
        static readonly System.Func<Vector3, Vector3> SteerCamera = at =>
        {
            if (steered == null || !steered.SeventhNow || steered.SeenSpeed < 5f) return Vector3.zero;
            var way = WayLine.Of(steered.team);
            if (way == null) return Vector3.zero;
            float near = way.Nearest(steered.FeetPoint, out Vector3 on);
            if (Flat(steered.FeetPoint - on).sqrMagnitude > GiantFeel.RushNear * GiantFeel.RushNear) return Vector3.zero;
            // (a good way ahead, so that it is seen before it is run)
            Vector3 d = Flat(way.At(near + 7f) - way.At(near));
            return d.sqrMagnitude > 4f ? d.normalized : Vector3.zero;
        };

        /// <summary>While it rushes the camera of its own player turns with the way (its effect asks each frame; null: no longer).</summary>
        public static void SteerWith(RagdollPawn pawn)
        {
            steered = pawn;
            if (pawn != null) { if (OrbitCamera.Steer == null) OrbitCamera.Steer = SteerCamera; }
            else if (OrbitCamera.Steer == SteerCamera) OrbitCamera.Steer = null;
        }
    }
}
