using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2027-01-01 (Sword Fight, every driven ultimate; the user: "궁극기 밸런스도 맞춰줘 너무 한 기물만 편향 되지 않게 특히 비숍은 너무
    /// 사기야 다 죽이잖아 아무리 궁극기여도 다 죽이면 안돼"): one ultimate sends at most a share of the other team off the board
    /// (PawnRushSkillParams.ultOutShare, half: two of four, two of three, one of two). It counts as it plays - everyone it threw
    /// toward the edge or past it, everyone it struck who fell some other way - and once it has had them, whoever it strikes
    /// next is thrown, floored and counted for the judgement as before, but comes down on the board: the throw is cut short
    /// inside the edge, clear of the rook statues, on a square that still has its floor. Where one blow takes several, those
    /// nearest the edge are the ones that go off. The host's alone (the throws are); 0 (Pawn Rush): nothing here is read.
    /// </summary>
    public partial class RagdollPawn
    {
        /// <summary>Those this ultimate sent off the board, once a time.</summary>
        readonly List<RagdollPawn> driveOut = new List<RagdollPawn>();
        static readonly List<RagdollPawn> ultOrder = new List<RagdollPawn>();

        /// <summary>A throw that ends this near the edge (m inside it) counts as one over it: a body rolls on.</summary>
        const float UltEdgeNear = 1f;
        /// <summary>How a loose body slows once it is down on the board (m/s2): what it slides and rolls on by (the rook's pins
        /// went 3-5 m on, and off, from where they were thrown to).</summary>
        const float UltSlow = 5f;

        static bool UltLimited(PawnRushSkillParams s) => s != null && s.ultOutShare > 0f && QdZoned(s);

        /// <summary>The most of the other team this ultimate may send off the board.</summary>
        int UltOutMost(PawnRushSkillParams s)
        {
            int enemies = 0;
            foreach (var p in All)
                if (p != null && p != this && IsEnemyOf(p)) enemies++;
            return Mathf.Max(1, Mathf.CeilToInt(enemies * s.ultOutShare - 1e-3f));
        }

        /// <summary>How far inside the board's nearest edge <paramref name="p"/> is (m; below 0 outside it).</summary>
        static float UltRoom(PawnRushSkillParams s, Vector3 p)
        {
            Rect z = s.qdZone;
            return Mathf.Min(Mathf.Min(p.x - z.xMin, z.xMax - p.x), Mathf.Min(p.z - z.yMin, z.yMax - p.z));
        }

        /// <summary>How many it has sent off so far: those thrown there, and any it struck who went over all the same.</summary>
        int UltOuts(PawnRushSkillParams s)
        {
            int n = driveOut.Count;
            foreach (var p in driveHit)
            {
                if (p == null || driveOut.Contains(p)) continue;
                Vector3 hips = p.bodies[0].position;
                if (p.NetworkPuppet || hips.y < s.qdZoneY - 0.8f || UltRoom(s, hips) < -0.5f) n++;
            }
            return n;
        }

        /// <summary>May this blow send <paramref name="e"/> off the board? Yes takes one of the places.</summary>
        bool UltSendOff(PawnRushSkillParams s, RagdollPawn e)
        {
            if (!UltLimited(s)) return true;
            if (UltOuts(s) >= UltOutMost(s)) return false;
            driveOut.Add(e);
            return true;
        }

        /// <summary>Where a throw of <paramref name="e"/> to <paramref name="to"/> comes down: there, or - the limit reached - on
        /// the board short of it. <paramref name="pace"/>: thrown as a loose body, how fast it comes down (m/s for each metre of
        /// the throw; 0: carried there upright) - where it lies in the end is what counts, and a short throw is shorter by
        /// what it slides on.</summary>
        Vector3 UltThrowTo(PawnRushSkillParams s, RagdollPawn e, Vector3 to, float pace = 0f)
        {
            if (!UltLimited(s)) return to;
            Vector3 from = e.bodies[0].position, way = Flat(to - from);
            float far = way.magnitude, slide = pace * pace / (2f * UltSlow);
            Vector3 lies = far > 0.05f ? to + way * (slide * far) : to;
            bool near = UltRoom(s, lies) < UltEdgeNear;
            if (!near && UltOuts(s) < UltOutMost(s))
            {
                e.UltKeepOn(s);   // (it is to stay on, and takes no place: one that slid off all the same was a third gone)
                return to;
            }
            if (near && UltSendOff(s, e)) return UltOver(s, from, to, slide);
            Vector3 at = UltOnBoard(s, to);
            e.UltKeepOn(s);
            if (slide <= 0f) return at;
            // d + slide d2 = the way there.
            way = Flat(at - from);
            far = way.magnitude;
            if (far < 0.05f) return at;
            float d = (Mathf.Sqrt(1f + 4f * slide * far) - 1f) / (2f * slide);
            Vector3 p = from + way * (d / far);
            return new Vector3(p.x, at.y, p.z);
        }

        // A throw kept short could still slide off over the edge, seconds later (the rook's third, in one cast of five): while
        // it lies loose, whoever was kept is slowed as it nears the edge and stops short of it.
        float ultKeepFor;
        bool ultKeepLay;
        Rect ultKeepZone;

        void UltKeepOn(PawnRushSkillParams s)
        {
            ultKeepFor = 3.5f;
            ultKeepLay = false;
            ultKeepZone = s.qdZone;
        }

        /// <summary>Every physics step (the host's): until it is up again, or 3.5 s.</summary>
        void UltKeepStep(float dt)
        {
            if (ultKeepFor <= 0f) return;
            ultKeepFor -= dt;
            if (State == PawnState.Ragdoll) ultKeepLay = true;
            else
            {
                if (ultKeepLay) ultKeepFor = 0f;
                return;
            }
            Vector3 at = bodies[0].position;
            Rect z = ultKeepZone;
            float east = UltKeepMost(z.xMax - at.x), west = UltKeepMost(at.x - z.xMin), north = UltKeepMost(z.yMax - at.z), south = UltKeepMost(at.z - z.yMin);
            foreach (var b in bodies)
            {
                if (b == null || b.isKinematic) continue;
                Vector3 v = b.linearVelocity;
                float x = Mathf.Clamp(v.x, -west, east), y = Mathf.Clamp(v.z, -south, north);
                if (x != v.x || y != v.z) b.linearVelocity = new Vector3(x, v.y, y);
            }
        }

        /// <summary>The fastest it may go toward an edge <paramref name="room"/> m off (stopping at 9 m/s2, 0.7 m short of it).</summary>
        static float UltKeepMost(float room) => Mathf.Sqrt(2f * 9f * Mathf.Max(0f, room - 0.7f));

        /// <summary>A throw that has taken a place goes all the way: up to 2.5 m further, until it lies clear of the edge (one left
        /// hanging on it had used up the place for nothing).</summary>
        static Vector3 UltOver(PawnRushSkillParams s, Vector3 from, Vector3 to, float slide)
        {
            Vector3 way = Flat(to - from);
            float far = way.magnitude;
            if (far < 0.05f) return to;
            way /= far;
            for (float more = 0f; more <= 2.5f; more += 0.25f)
            {
                float d = far + more;
                if (UltRoom(s, from + way * (d + slide * d * d)) <= -0.8f) return to + way * more;
            }
            return to;
        }

        /// <summary><paramref name="to"/> moved onto the board: two thirds of a square inside its edge, beside the
        /// statues, on the nearest floor toward the middle where a square has fallen.</summary>
        static Vector3 UltOnBoard(PawnRushSkillParams s, Vector3 to)
        {
            Rect z = s.qdZone;
            float square = Mathf.Max(0.5f, s.famSquare), inset = Mathf.Clamp(0.65f * square, 1.2f, 1.7f);
            Vector3 mid = new Vector3(z.center.x, s.qdZoneY, z.center.y);
            Vector3 at = new Vector3(Mathf.Clamp(to.x, z.xMin + inset, z.xMax - inset), s.qdZoneY, Mathf.Clamp(to.z, z.yMin + inset, z.yMax - inset));
            for (int i = 0; i < 10; i++)
            {
                Vector3 q = QdZoneAim(s, at);
                var f = DriveFloor(q, 3f, 6f);
                if (f.HasValue && f.Value.y >= s.qdZoneY - 1f) return new Vector3(q.x, f.Value.y, q.z);
                at = Vector3.MoveTowards(at, mid, 0.5f * square);
            }
            return QdZoneAim(s, mid);
        }

        /// <summary>Every piece, those nearest the board's edge first where there is a limit (they are the ones a blow on
        /// several sends off); as they stand otherwise.</summary>
        List<RagdollPawn> UltTargets(PawnRushSkillParams s)
        {
            if (!UltLimited(s)) return All;
            ultOrder.Clear();
            ultOrder.AddRange(All);
            ultOrder.RemoveAll(p => p == null);
            ultOrder.Sort((a, b) => UltRoom(s, a.bodies[0].position).CompareTo(UltRoom(s, b.bodies[0].position)));
            return ultOrder;
        }
    }
}
