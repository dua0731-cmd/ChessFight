using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1033 B-궁 성검 소환, Bc1!! (사용자 12-08, over a previz video: "비숍 궁극기는 이런식으로 할거야 … 칼은 실제 비숍 검으로
    /// 진행을 할거야 … 연출은 동영상에서 보는 것보다 훨씬 멋있는 연출을 해줘"): Sword Fight's bishop ultimate
    /// (SwordFightSkills.RushUltOf; Pawn Rush keeps 롱 다이애거널). Nothing to steer: the key plays it out.
    ///
    ///   the rise     he floats slowly up hdLift m over where he stood (hdRise s) and hangs there, facing the board's middle
    ///   the holes    (2027-01-01, R1033 ⑧, hdHole - Sword Fight; the user: "비숍은 너무 사기야 다 죽이잖아") hdHole s before the chains
    ///                a hole of ink opens under each enemy, where its run would bring it by then, and stays; the chains take only
    ///                those within hdHoleR m of one. Nobody: no sword, he comes down at once
    ///   the chains   every enemy on the board that a skill may touch (not under its respawn protection) is bound: floored and
    ///                held where it is, lifted a little as the chain catches it (hdChain s)
    ///   the drag     the chains reel them in to the board's four middle squares (d4 · e4 · d5 · e5), each to the nearest
    ///                free one (past four, the least taken), over hdDrag s - slowly, heave by heave (HdReel, ② 다듬기 5) -
    ///                and hold them there
    ///   the sword    a gate opens in the sky over the middle and his own sword comes down out of it, a giant (the screens,
    ///                PawnRushSkillFx.HolyDescent.cs), over hdDescend s, the last hdPlunge of it a plunge
    ///   the blow     it goes into the board between the four: everyone it holds is thrown out along the diagonal it stands
    ///                on, over the board's edge, hdPast m past it, and falls (UltStrike each: Sword Fight credits the bishop
    ///                with the falls, SwordFightMatch.OnRushFx)
    ///                (ultOutShare, RagdollPawn.UltLimit.cs: only half of the other team goes over the edge - those who were
    ///                caught nearest the middle - the others come down hdShort m from the middle, floored)
    ///   the end      hdAfter s on, he comes down where he rose (hdDown s); the judgement by how many it threw
    ///
    /// With no board (Pawn Rush's test scene: a zone of width 0) the middle is hdAhead m ahead of him and the enemies within
    /// hdReach m of it are bound; the blow throws them hdPast m out from it.
    ///
    /// planNote: the stage (HdStageMask) and how many are bound (HdBoundShift, 0-15); planPoint the middle (the four squares'
    /// shared corner, on the board). DriveState at each stage (count: the stage, size: its time); DriveWarn for each one
    /// bound (target: it, count: its square 0-3, size: the chain's time); DriveLand at the blow (count: how many it threw).
    /// Not seen in Unity yet.
    /// </summary>
    public partial class RagdollPawn
    {
        public const int HdStageMask = 7, HdBoundShift = 3;
        public const int HdRise = 0, HdBind = 1, HdDrag = 2, HdSword = 3, HdBlow = 4, HdDown = 5;
        /// <summary>No stage: DriveState's count for a hole opening (target: whose, at: its middle, size: until the chains).</summary>
        public const int HdHole = 6;

        sealed class HdHeld
        {
            public RagdollPawn p;
            public int square;
            /// <summary>Its hips where the chain caught it, and the point over its square they are reeled in to.</summary>
            public Vector3 from, spot;
            /// <summary>The blow's arc: from, its high point (a Bezier's middle), where it leaves the board; its last point.</summary>
            public Vector3 outFrom, outMid, outTo, last;
            public bool thrown, released;
        }

        int hdStage;
        float hdT, hdBlowT;
        bool hdFlying;
        Vector3 hdFrom, hdHover, hdLand, hdSelfLast;
        readonly List<HdHeld> hdHeld = new List<HdHeld>();
        static readonly List<RagdollPawn> hdFound = new List<RagdollPawn>();
        readonly List<Vector3> hdHoles = new List<Vector3>();
        bool hdHoled;

        /// <summary>Its whole time (s; the comeback does not scale it).</summary>
        static float HdTotal(PawnRushSkillParams s) => s.hdRise + s.hdChain + s.hdDrag + s.hdDescend + s.hdAfter + s.hdDown;

        /// <summary>The reel's pulls over the drag (② 다듬기 5): the drum heaves them in HdPulls times.</summary>
        public const int HdPulls = 5;

        /// <summary>② 다듬기 5 (사용자 12-09 "비숍 상대를 끌어 당길 때 천천히 끌어 당기는 연출을 하고"): how far the drag has
        /// brought them, 0..1, at <paramref name="u"/> of its time - slowly and heavily: HdPulls heaves of the drum (each
        /// moving them in its first 55 % and then holding), over a slow start and a slow end. Rising only. The screens wind
        /// the drum and clank on each heave by the same curve (PawnRushSkillFx.HolyDescent.cs).</summary>
        public static float HdReel(float u)
        {
            u = Mathf.Clamp01(u);
            float x = u * HdPulls, i = Mathf.Min(Mathf.Floor(x), HdPulls);
            float heave = i >= HdPulls ? 0f : Smooth01(Mathf.Clamp01((x - i) / 0.55f));
            return Mathf.Lerp(Smooth01(u), (i + heave) / HdPulls, 0.6f);
        }

        /// <summary>A square's side (m): the board's (famSquare), Pawn Rush's own otherwise.</summary>
        static float HdSquare(PawnRushSkillParams s) => Mathf.Max(0.5f, s.famSquare);

        /// <summary>The way from the middle to square <paramref name="sq"/> of the four (0 a-side near, 1 h-side near, 2 a-side
        /// far, 3 h-side far: -x-z, +x-z, -x+z, +x+z), flat and unit.</summary>
        public static Vector3 HdSquareWay(int sq) => new Vector3((sq & 1) != 0 ? 1f : -1f, 0f, (sq & 2) != 0 ? 1f : -1f).normalized;

        /// <summary>Square <paramref name="sq"/>'s centre on the floor (every PC: the middle is the caster's planPoint).</summary>
        public static Vector3 HdSquarePoint(PawnRushSkillParams s, Vector3 middle, int sq)
        {
            float h = HdSquare(s) * 0.5f;
            return middle + new Vector3((sq & 1) != 0 ? h : -h, 0f, (sq & 2) != 0 ? h : -h);
        }

        /// <summary>The middle: the board's (its four middle squares' shared corner, at its height); with no board, the floor
        /// hdAhead m ahead of him.</summary>
        Vector3 HdMiddle(PawnRushSkillParams s)
        {
            if (QdZoned(s)) return new Vector3(s.qdZone.center.x, s.qdZoneY, s.qdZone.center.y);
            Vector3 ahead = FeetPoint + AimFlat() * s.hdAhead;
            return DriveFloor(ahead, 4f, 12f) ?? FeetPoint;
        }

        /// <summary>An enemy the chains take: one a skill may touch (not shielded, not in the water, on this machine's
        /// physics), on the board (over it, not falling past it) or, with no board, within hdReach m of the middle.
        /// R1049 (ultSparesUlts, Sword Fight only): not one driving an ultimate of its own as the chains go out (UltSpared) -
        /// they go out once a cast (HdBindAll), so it is not bound later by this one either.</summary>
        bool HdFoe(PawnRushSkillParams s, RagdollPawn e)
        {
            if (e == null || e == this || !IsEnemyOf(e) || e.NetworkPuppet || e.SkillUntargetable || e.Floating) return false;
            if (!e.gameObject.activeInHierarchy) return false;
            if (UltSpared(e)) return false;   // R1049
            Vector3 hips = e.bodies[0].position;
            if (QdZoned(s))
            {
                Rect z = s.qdZone;
                const float m = 0.6f;
                return hips.x > z.xMin - m && hips.x < z.xMax + m && hips.z > z.yMin - m && hips.z < z.yMax + m && hips.y > s.qdZoneY - 1f;
            }
            return Flat(hips - planPoint).magnitude <= s.hdReach && Mathf.Abs(hips.y - planPoint.y) <= 8f;
        }

        void UpdateHolyDescent(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || !CanStartSkill(true)) break;
                    BeginDrive(s, PawnRushSkillIds.HolyDescent, 0f, 0, "성검 소환", HdTotal(s));
                    DropHook();
                    DropRope();
                    EndClimbPose();
                    LetGo(0.3f);
                    hdHeld.Clear();
                    hdHoles.Clear();
                    hdHoled = false;
                    hdStage = HdRise;
                    hdT = hdBlowT = 0f;
                    hdFlying = true;
                    hdFrom = hdSelfLast = bodies[0].position;
                    planPoint = HdMiddle(s);
                    planDir = FlatDir(planPoint - FeetPoint, AimFlat());
                    hdHover = hdFrom + Vector3.up * HdLiftUnder(s, hdFrom);
                    Fx(SkillFxKind.DriveState, null, planPoint, planDir, HdRise, s.hdRise);   // (at: the middle, for every PC)
                    HdNote();
                    break;
                case PlanPhase.Active:
                    planTime += dt;
                    hdT += dt;
                    grabImmune = Mathf.Max(grabImmune, 0.25f);
                    TakeClick();
                    TakeRight();
                    TakeJump();
                    HdStep(s, dt);
                    HdNote();
                    break;
                case PlanPhase.Recovery:
                    HdThrowStep(s, dt);   // (anyone still on its way out)
                    UpdateDriveRecovery(s, dt);
                    break;
                default:
                    EndPlanSkill();
                    break;
            }
        }

        void HdNote()
        {
            planNote = (byte)((hdStage & HdStageMask) | (Mathf.Clamp(hdHeld.Count, 0, 15) << HdBoundShift));
        }

        /// <summary>How high he may float over <paramref name="hips"/>: hdLift, below a ceiling.</summary>
        float HdLiftUnder(PawnRushSkillParams s, Vector3 hips)
        {
            float up = s.hdLift;
            foreach (var h in Physics.RaycastAll(hips, Vector3.up, up + 2f, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider.GetComponentInParent<RagdollPawn>() == null) up = Mathf.Min(up, h.distance - 1.6f);
            return Mathf.Max(0f, up);
        }

        void HdTo(PawnRushSkillParams s, int stage, float seconds)
        {
            hdStage = stage;
            hdT = 0f;
            Fx(SkillFxKind.DriveState, null, planPoint, planDir, stage, seconds);
        }

        void HdStep(PawnRushSkillParams s, float dt)
        {
            HdFlySelf(s, dt);
            switch (hdStage)
            {
                case HdRise:
                    if (s.hdHole > 0f && !hdHoled && hdT >= s.hdRise - s.hdHole) HdOpenHoles(s);
                    if (hdT >= s.hdRise) HdBindAll(s);
                    break;
                case HdBind:
                    HdHoldAll(s, dt);
                    if (hdT < s.hdChain) break;
                    if (s.hdHole > 0f && hdHeld.Count == 0) HdGoDown(s);   // (nobody in a hole: no sword)
                    else HdTo(s, HdDrag, s.hdDrag);
                    break;
                case HdDrag:
                    HdHoldAll(s, dt);
                    if (hdT >= s.hdDrag) HdTo(s, HdSword, s.hdDescend);
                    break;
                case HdSword:
                    HdHoldAll(s, dt);
                    if (hdT >= s.hdDescend) HdBlowNow(s);
                    break;
                case HdBlow:
                    HdThrowStep(s, dt);
                    if (hdT >= s.hdAfter) HdGoDown(s);
                    break;
                case HdDown:
                    HdThrowStep(s, dt);
                    if (hdT >= s.hdDown)
                    {
                        hdFlying = false;
                        EndFlight(Vector3.zero);
                        KeepSkillLandingSafe();
                        FinishDrive(s);
                    }
                    break;
            }
        }

        void HdGoDown(PawnRushSkillParams s)
        {
            hdFrom = bodies[0].position;
            hdLand = (DriveFloor(hdFrom, 1f, 40f) ?? hdFrom - Vector3.up * standHeight) + Vector3.up * standHeight;
            HdTo(s, HdDown, s.hdDown);
        }

        /// <summary>R1033 ⑧: a hole under each enemy the chains could take, where its run would have it when they go out, on the
        /// board; every PC is told each one's middle.</summary>
        void HdOpenHoles(PawnRushSkillParams s)
        {
            hdHoled = true;
            hdHoles.Clear();
            foreach (var e in All)
            {
                if (!HdFoe(s, e)) continue;
                Vector3 run = Flat(e.bodies[0].linearVelocity) * (s.hdHole * s.hdHoleLead);
                Vector3 at = e.FeetPoint + Vector3.ClampMagnitude(run, s.hdHoleFar);
                if (QdZoned(s))
                {
                    Rect z = s.qdZone;
                    at = new Vector3(Mathf.Clamp(at.x, z.xMin, z.xMax), s.qdZoneY, Mathf.Clamp(at.z, z.yMin, z.yMax));
                }
                hdHoles.Add(at);
                Fx(SkillFxKind.DriveState, e, at, planDir, HdHole, s.hdHole);
            }
        }

        bool HdInHole(PawnRushSkillParams s, RagdollPawn e)
        {
            Vector3 feet = e.FeetPoint;
            foreach (var h in hdHoles)
                if (Flat(feet - h).sqrMagnitude <= s.hdHoleR * s.hdHoleR) return true;
            return false;
        }

        /// <summary>The bishop: up over the rise, hanging there (a slow breath) facing the middle, down at the end.</summary>
        void HdFlySelf(PawnRushSkillParams s, float dt)
        {
            Vector3 want;
            if (hdStage == HdRise) want = Vector3.Lerp(hdFrom, hdHover, Smooth01(hdT / Mathf.Max(0.05f, s.hdRise)));
            else if (hdStage == HdDown) want = Vector3.Lerp(hdFrom, hdLand, Smooth01(hdT / Mathf.Max(0.05f, s.hdDown)));
            else want = hdHover + Vector3.up * (Mathf.Sin(planTime * 1.7f) * 0.07f);
            Face(planPoint - bodies[0].position);
            Fly(want, (want - hdSelfLast) / Mathf.Max(1e-4f, dt), 0f, default, 16f);
            hdSelfLast = want;
        }

        /// <summary>The chains: every enemy on the board bound, floored for all the time until the blow and after it, given a
        /// square of the four.</summary>
        void HdBindAll(PawnRushSkillParams s)
        {
            hdHeld.Clear();
            hdFound.Clear();
            foreach (var e in All)
                if (HdFoe(s, e) && (s.hdHole <= 0f || HdInHole(s, e))) hdFound.Add(e);
            Vector3 mid = planPoint;
            hdFound.Sort((a, b) => Flat(a.bodies[0].position - mid).sqrMagnitude.CompareTo(Flat(b.bodies[0].position - mid).sqrMagnitude));
            var taken = new int[4];
            float hold = s.hdChain + s.hdDrag + s.hdDescend + s.hdThrowTime + s.hdKnock;
            foreach (var e in hdFound)
            {
                Vector3 hips = e.bodies[0].position;
                // The nearest square among the least taken.
                int least = Mathf.Min(Mathf.Min(taken[0], taken[1]), Mathf.Min(taken[2], taken[3])), sq = 0;
                float best = float.MaxValue;
                for (int i = 0; i < 4; i++)
                {
                    if (taken[i] != least) continue;
                    float d = Flat(hips - HdSquarePoint(s, mid, i)).sqrMagnitude;
                    if (d < best) { best = d; sq = i; }
                }
                int share = taken[sq]++;
                // A second on the same square stands a little off its centre, round it.
                Vector3 off = share == 0 ? Vector3.zero : Quaternion.Euler(0f, share * 120f, 0f) * HdSquareWay(sq) * (HdSquare(s) * 0.28f);
                Vector3 floor = HdSquarePoint(s, mid, sq) + off;
                if (!QdZoned(s)) floor = DriveFloor(floor, 3f, 8f) ?? floor;
                if (e.SkillRunning) e.ClearSkills();
                e.Knockdown("성검 소환: 사슬", hold);
                driveHit.Add(e);
                hdHeld.Add(new HdHeld
                {
                    p = e, square = sq, from = hips, last = hips,
                    spot = floor + Vector3.up * (e.standHeight + s.hdHoldUp),
                });
                e.LastSkillHit = "성검 소환: 사슬에 묶여 가운데로";
                Fx(SkillFxKind.DriveWarn, e, e.FeetPoint, FlatDir(mid - hips, planDir), sq, s.hdChain);
            }
            HdTo(s, HdBind, s.hdChain);
            Log($"성검 소환: 묶은 적 {hdHeld.Count}");
        }

        /// <summary>Those bound: held where they were caught (lifted a little once the chain gets there), reeled in to their
        /// squares over the drag (low over the floor, slowly, heave by heave, writhing), held there under the sword.</summary>
        void HdHoldAll(PawnRushSkillParams s, float dt)
        {
            float reach = s.hdChain * 0.55f;   // (the chain's flight on the screens: it catches them then)
            for (int i = hdHeld.Count - 1; i >= 0; i--)
            {
                var h = hdHeld[i];
                var e = h.p;
                if (e == null || e.NetworkPuppet || e.Floating)
                {
                    hdHeld.RemoveAt(i);
                    continue;
                }
                Vector3 caught = h.from + Vector3.up * s.hdCatchLift, want;
                if (hdStage == HdBind)
                    want = hdT < reach ? h.from : Vector3.Lerp(h.from, caught, Smooth01((hdT - reach) / Mathf.Max(0.05f, s.hdChain - reach)));
                else if (hdStage == HdDrag)
                {
                    // Reeled in slowly, heave by heave (HdReel), writhing against it.
                    float u = Mathf.Clamp01(hdT / Mathf.Max(0.05f, s.hdDrag));
                    float k = HdReel(u);
                    float writhe = 0.04f * (1f - u * 0.5f);
                    want = Vector3.Lerp(caught, h.spot, k) + Vector3.up * (Mathf.Sin(Mathf.PI * k) * s.hdDragArc)
                        + new Vector3(Mathf.Sin(planTime * 17f + i * 1.3f), 0f, Mathf.Sin(planTime * 13f + i * 2.1f)) * writhe;
                }
                else
                {
                    // Under the sword: held, struggling harder as it comes.
                    float u = Mathf.Clamp01(hdT / Mathf.Max(0.05f, s.hdDescend));
                    float shake = 0.03f + 0.06f * u * u;
                    want = h.spot + new Vector3(Mathf.Sin(planTime * 23f + i * 1.7f), Mathf.Sin(planTime * 31f + i * 2.9f) * 0.5f, Mathf.Sin(planTime * 27f + i)) * shake;
                }
                e.Fly(want, (want - h.last) / Mathf.Max(1e-4f, dt), 0f, default, 18f);
                h.last = want;
            }
        }

        /// <summary>The blow: everyone held is thrown out along its diagonal, over the board's edge (with no board, hdPast m out).</summary>
        void HdBlowNow(PawnRushSkillParams s)
        {
            Vector3 mid = planPoint;
            int n = 0;
            hdBlowT = 0f;
            foreach (var h in hdHeld)
            {
                var e = h.p;
                if (e == null || e.NetworkPuppet) continue;
                Vector3 hips = e.bodies[0].position;
                Vector3 away = FlatDir(hips - mid, HdSquareWay(h.square));
                // (Sword Fight's limit, RagdollPawn.UltLimit.cs: half of them over the edge, the others down on the board.)
                bool off = UltSendOff(s, e);
                if (!off) e.UltKeepOn(s);
                Vector3 to = (off ? HdOut(s, mid, away) : UltOnBoard(s, mid + away * s.hdShort)) + Vector3.up * (e.standHeight + 0.2f);
                h.outFrom = hips;
                h.outTo = to;
                // The Bezier's middle point set so the arc's top (halfway) is hdThrowTop over the higher end.
                Vector3 m = Vector3.Lerp(hips, to, 0.5f);
                float top = Mathf.Max(hips.y, to.y) + s.hdThrowTop;
                m.y = 2f * top - 0.5f * (hips.y + to.y);
                h.outMid = m;
                h.thrown = true;
                h.released = false;
                n++;
                Fx(SkillFxKind.UltStrike, e, hips, away, n, 0f);
                e.Knockdown("성검 소환: 성검", s.hdThrowTime + s.hdKnock);
                e.LastSkillHit = $"성검 소환: 성검에 {Flat(to - hips).magnitude:0} m 날아감";
            }
            Fx(SkillFxKind.DriveLand, null, mid, planDir, n, HdSquare(s));
            FeelHit(null, mid, planDir, FeelUltimate, Mathf.Max(1, n), false);
            HdTo(s, HdBlow, s.hdAfter);
            Log($"성검 소환: 성검이 꽂힘, 날린 적 {n}");
        }

        /// <summary>Where one thrown from the middle along <paramref name="away"/> leaves: hdPast m past the board's edge that
        /// way, at the board's height (off the board there is no floor: it falls); with no board, hdPast m out, on the floor
        /// there if any.</summary>
        static Vector3 HdOut(PawnRushSkillParams s, Vector3 mid, Vector3 away)
        {
            if (!QdZoned(s))
            {
                Vector3 p = mid + away * s.hdPast;
                return DriveFloor(p, 4f, 12f) ?? p;
            }
            Rect z = s.qdZone;
            float t = float.MaxValue;
            if (away.x > 1e-4f) t = Mathf.Min(t, (z.xMax - mid.x) / away.x);
            if (away.x < -1e-4f) t = Mathf.Min(t, (z.xMin - mid.x) / away.x);
            if (away.z > 1e-4f) t = Mathf.Min(t, (z.yMax - mid.z) / away.z);
            if (away.z < -1e-4f) t = Mathf.Min(t, (z.yMin - mid.z) / away.z);
            if (t == float.MaxValue) t = 0f;
            Vector3 q = mid + away * (Mathf.Max(0f, t) + s.hdPast);
            q.y = s.qdZoneY;
            return q;
        }

        /// <summary>Those thrown, carried along their arcs (hdThrowTime s), then let go at the arc's speed: off the board they
        /// fall.</summary>
        void HdThrowStep(PawnRushSkillParams s, float dt)
        {
            bool any = false;
            foreach (var h in hdHeld)
                if (h.thrown && !h.released) any = true;
            if (!any) return;
            hdBlowT += dt;
            float time = Mathf.Max(0.1f, s.hdThrowTime), u = Mathf.Clamp01(hdBlowT / time);
            foreach (var h in hdHeld)
            {
                if (!h.thrown || h.released) continue;
                var e = h.p;
                if (e == null || e.NetworkPuppet)
                {
                    h.released = true;
                    continue;
                }
                if (u >= 1f)
                {
                    // The arc's speed at its end (a Bezier's: 2 (end - middle) / time).
                    e.EndFlight(2f * (h.outTo - h.outMid) / time);
                    h.released = true;
                    continue;
                }
                float a = 1f - u;
                Vector3 p = a * a * h.outFrom + 2f * a * u * h.outMid + u * u * h.outTo;
                e.Fly(p, (p - h.last) / Mathf.Max(1e-4f, dt), 0f, default, 22f);
                h.last = p;
            }
        }

        /// <summary>When it ends early or as it should (ClearDrive): the bishop and anyone still held let go, those held
        /// floored only a moment more.</summary>
        void ClearHolyDescent()
        {
            if (hdFlying)
            {
                hdFlying = false;
                EndFlight();
            }
            foreach (var h in hdHeld)
            {
                var e = h.p;
                if (e == null || e.NetworkPuppet || (h.thrown && h.released)) continue;
                e.EndFlight();
                if (!h.thrown) e.Knockdown("성검 소환: 풀려남", 0.6f);
            }
            hdHeld.Clear();
        }
    }
}
