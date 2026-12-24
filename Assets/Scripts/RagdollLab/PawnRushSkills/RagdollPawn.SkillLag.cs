using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R819 (2026-11-24, 사용자 "폰 러쉬 스킬 판정이 온라인에서 애매하대 온라인에서는 뛰고 계속 움직이고 하니까 스킬이 안 걸릴 때도 있어",
    /// "각 기물별 … 알아서 진행해"): the Pawn Rush skills judged online as the caster saw them. The host runs every skill against
    /// the pieces where they are now; a client aimed at a picture <see cref="SkillViewLag"/> seconds older (its playback delay and
    /// its round trip, <see cref="SkillLag"/>), so a running or jumping target it had in its sights was often out of the host's
    /// cone or range by then and the skill did nothing. Every piece keeps a short trail of its hips, chest and head (the host's;
    /// a client's puppets record nothing), and the skills' target searches count a piece that fits either where it is or where
    /// the caster's screen showed it (<see cref="SeenBy"/>). What a skill then does to the piece - the pull, the stomp, the
    /// push - still goes by where it really is. Offline and for the host's own player the lag is 0 and nothing changes.
    ///
    /// R1137 (2026-12-22, BUGS_FOUND_R1134 S1): the set 4판's skills had been left out of it. They measure from the caster's own
    /// body (its cells, its back, the beam from its chest), and a client's screen draws its own piece as late as the others
    /// (SteamPawnRushLink.Playback): for them the picture is everyone where they were, the caster too (<see cref="Look4"/>).
    /// </summary>
    public partial class RagdollPawn
    {
        /// <summary>How old (s) this pawn's player's picture of the others is on the host (0: the host's own, a bot, offline).
        /// Set by the online link from what the client reports with its input; at most <see cref="SkillLag.MostSeconds"/>.</summary>
        public float SkillViewLag
        {
            get => skillViewLag;
            set => skillViewLag = Mathf.Clamp(value, 0f, SkillLag.MostSeconds);
        }

        float skillViewLag;

        /// <summary>The trail: 0.4 s at 120 physics steps a second (0.8 s at 60), past the longest look-back.</summary>
        const int TrailSteps = 48, TrailWide = 13;   // (hips, chest, head, the hips' way, up)
        readonly SkillTrail skillTrail = new SkillTrail(TrailSteps, TrailWide);
        readonly float[] trailRow = new float[TrailWide];

        /// <summary>Below this the look-back is not worth a second test (s).</summary>
        const float LagWorthIt = 0.02f;

        /// <summary>The trail's step: the hips, the chest and the head as they are at the start of this physics step; R1137: the
        /// way the hips face, and whether it is up (a client's screen takes a piece's facing from its hips too, while it is
        /// up: FaceFromPose).</summary>
        void RecordSkillTrail()
        {
            if (PawnRushSkills == null || NetworkPuppet) return;
            Put(0, bodies[0].position);
            Put(3, bodies[(int)BodyId.Chest].position);
            Put(6, bodies[(int)BodyId.Head].position);
            bool up = State == PawnState.Active;
            Vector3 way = Flat(bodies[0].rotation * Vector3.forward);
            Put(9, up && way.sqrMagnitude > 0.1f ? way.normalized : FlatDir(facing));
            trailRow[12] = up ? 1f : 0f;
            skillTrail.Add(Time.fixedTimeAsDouble, trailRow);
        }

        void Put(int at, Vector3 v)
        {
            trailRow[at] = v.x;
            trailRow[at + 1] = v.y;
            trailRow[at + 2] = v.z;
        }

        /// <summary>A piece's hips, chest and head as they were <paramref name="ago"/> seconds back (from its trail).</summary>
        public bool TrailAt(float ago, out Vector3 pelvis, out Vector3 chest, out Vector3 head)
        {
            pelvis = bodies[0].position;
            chest = bodies[(int)BodyId.Chest].position;
            head = bodies[(int)BodyId.Head].position;
            if (skillTrail.Count == 0 || !skillTrail.At(Time.fixedTimeAsDouble - ago, trailRow)) return false;
            pelvis = new Vector3(trailRow[0], trailRow[1], trailRow[2]);
            chest = new Vector3(trailRow[3], trailRow[4], trailRow[5]);
            head = new Vector3(trailRow[6], trailRow[7], trailRow[8]);
            return true;
        }

        /// <summary>Where <paramref name="other"/> was on this pawn's player's screen (<see cref="SkillViewLag"/> back). False when
        /// there is no look-back to make (no lag, no trail): the piece's own place is the only one then.</summary>
        bool SeenBy(RagdollPawn other, out Vector3 pelvis, out Vector3 chest, out Vector3 head)
        {
            pelvis = chest = head = Vector3.zero;
            if (other == null || skillViewLag < LagWorthIt) return false;
            return other.TrailAt(skillViewLag, out pelvis, out chest, out head);
        }

        // ---------------------------------------------------------------- R1137: the picture (the set 4판's skills)
        //
        // A key is pressed, and an aim held, on a picture SkillViewLag old, the player's own piece as old as the others. So:
        //   - whom a skill picks at its key or along its aim (대각선 공격, 히힝!, 설교, 힘세지기's lift) is asked twice, by the
        //     skill's own rule: as everyone is now, as before, and of that picture, everyone there where they were. Two different
        //     ones: the one that was the nearer to the aim on that screen (NearerAim4, Off4). So whoever its player aimed at
        //     and the old rule had is never lost to another. The picture's counts only if it is still about there and nothing
        //     solid between (StillThere4; AimedFoe4 by the skill's own sight); nobody else of the picture in its place.
        //   - 뒷발차기 (143, and the older 62: one function), 0.2 s after its key, takes both.
        //   - 핀!'s beam turns onto one it was about to stop there who has run off its line, when it still stops everyone the
        //     aim itself does. Whom it stops is asked of the beam as it is drawn, now.
        //   - what the skill then does - the throw, the pin, the push - starts from where everyone is now, as R819's.
        //   - what goes off later by itself (무엄하다!, 퀸 희생!!), what lands on a mark or a place every screen shows (점프&밟기,
        //     성수병) and what a moving body has to meet (첫 두걸음, the lunge, 히힝!'s end) is judged as everyone is now, as before:
        //     every screen shows it at that very moment, the caster's too, and one that got out in time is out.
        // Without a look-back (offline, the host's own player, a bot, a trail that does not go back that far) SeenSelf4 is
        // false and every skill is judged as it was before R1137.

        /// <summary>Off: the set 4판's skills go by where everyone is now alone, as before R1137 (to compare).</summary>
        public static bool PictureHits = true;

        /// <summary>One piece at one moment: its hips, chest and head, the way it faces (flat), and whether it was up.</summary>
        struct Look4
        {
            public Vector3 hips, chest, head, face;
            public bool up;
        }

        /// <summary>This piece now.</summary>
        Look4 LookNow4() => new Look4
        {
            hips = bodies[0].position,
            chest = bodies[(int)BodyId.Chest].position,
            head = bodies[(int)BodyId.Head].position,
            face = FlatDir(facing),
            up = State == PawnState.Active,
        };

        /// <summary>This piece <paramref name="ago"/> seconds back. False when its trail does not go back that far.</summary>
        bool LookBack4(float ago, out Look4 look)
        {
            look = default;
            double time = Time.fixedTimeAsDouble - ago;
            if (!skillTrail.Covers(time) || !skillTrail.At(time, trailRow)) return false;
            look.hips = new Vector3(trailRow[0], trailRow[1], trailRow[2]);
            look.chest = new Vector3(trailRow[3], trailRow[4], trailRow[5]);
            look.head = new Vector3(trailRow[6], trailRow[7], trailRow[8]);
            Vector3 way = new Vector3(trailRow[9], 0f, trailRow[11]);
            look.face = way.sqrMagnitude > 1e-4f ? way.normalized : FlatDir(facing);
            look.up = trailRow[12] > 0.999f;
            return true;
        }

        /// <summary>This piece in its own player's picture. False for one lying down there (no cells, no back to go by) and for
        /// one put or thrown elsewhere since (a swap, a way back: up and down does not count, a knight goes up at 8 m/s).</summary>
        bool SeenSelf4(out Look4 me)
        {
            me = default;
            return PictureHits && skillViewLag >= LagWorthIt && LookBack4(skillViewLag, out me) && me.up
                   && Flat(bodies[0].position - me.hips).sqrMagnitude <= SkillLag.MovedMost * SkillLag.MovedMost;
        }

        /// <summary><paramref name="other"/> in this piece's player's picture.</summary>
        bool SeenOn4(RagdollPawn other, out Look4 it)
        {
            it = default;
            return PictureHits && other != null && skillViewLag >= LagWorthIt && other.LookBack4(skillViewLag, out it);
        }

        /// <summary>One the picture has at <paramref name="it"/> has not been thrown or carried off since.</summary>
        static bool Stayed4(RagdollPawn o, in Look4 it) => (o.bodies[0].position - it.hips).sqrMagnitude <= SkillLag.MovedMost * SkillLag.MovedMost;

        /// <summary>One picked in the picture, as things stand now: there still (Stayed4), no farther across the floor than
        /// <paramref name="most"/>, no higher or lower than <paramref name="high"/>, nothing solid between.</summary>
        bool StillThere4(RagdollPawn o, float most, float high)
        {
            if (!SeenOn4(o, out var it) || !Stayed4(o, it)) return false;
            Vector3 d = o.bodies[0].position - bodies[0].position;
            return Flat(d).magnitude <= most && Mathf.Abs(d.y) <= high && InSight4(o);
        }

        /// <summary>The two picks of a skill that goes by the way of the aim, when they are not the same: whether the picture's
        /// (<paramref name="seen"/>) was the nearer to it there - and before the caster by it, not behind (it had turned round, its
        /// body drawn late). If not, the one of now (<paramref name="here"/>) was what its player looked at: out of reach there, or
        /// off the front of a body not turned yet.</summary>
        bool NearerAim4(in Look4 me, RagdollPawn seen, RagdollPawn here)
        {
            if (!SeenOn4(seen, out var it)) return false;
            float off = Vector3.Angle(AimFlat(), Flat(it.hips - me.hips));
            return off <= 90f && (!SeenOn4(here, out it) || off <= Vector3.Angle(AimFlat(), Flat(it.hips - me.hips)));
        }

        /// <summary><paramref name="o"/> as a pick goes by it: in the picture (<paramref name="seen"/>; false when it is not
        /// there) or now.</summary>
        bool LookAt4(RagdollPawn o, bool seen, out Look4 it)
        {
            if (seen) return SeenOn4(o, out it);
            it = o.LookNow4();
            return true;
        }

        /// <summary>One that only the picture had, for the skill test's list and the host's log (Player.log, "[SkillLag]": the
        /// pieces alone, no names).</summary>
        void SeenNote4(string skill, RagdollPawn o)
        {
            string how = $"보인 자리 {skillViewLag * 1000f:0} ms 전, 지금 {Flat(o.bodies[0].position - bodies[0].position).magnitude:0.0} m";
            Log($"{skill} → {o.DisplayName} ({how})");
            Debug.Log($"[SkillLag] {skill}: {ChessPieces.Name(piece)} → {ChessPieces.Name(o.piece)} ({how})");
        }

        /// <summary>The nearest point to <paramref name="p"/> on the segment <paramref name="a"/>..<paramref name="b"/>.</summary>
        static Vector3 NearestOnSegment(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float len = ab.sqrMagnitude;
            if (len < 1e-8f) return a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / len);
            return a + ab * t;
        }

        /// <summary>How near (m) the segment <paramref name="a"/>..<paramref name="b"/> comes to a piece's body: its hips, chest and
        /// head joined (a jumping piece's body is up where it is), and the point of the segment closest to it.</summary>
        static float SegmentToBody(Vector3 a, Vector3 b, RagdollPawn other, out Vector3 at)
        {
            Vector3 pelvis = other.bodies[0].position, head = other.bodies[(int)BodyId.Head].position;
            float best = float.MaxValue;
            at = a;
            // A few points along the body (hips to head): enough for a 0.2 m chain and a 0.6 m tall piece.
            for (int k = 0; k <= 4; k++)
            {
                Vector3 p = Vector3.Lerp(pelvis, head, k / 4f);
                Vector3 q = NearestOnSegment(a, b, p);
                float d = Vector3.Distance(p, q);
                if (d < best)
                {
                    best = d;
                    at = q;
                }
            }
            return best;
        }

        /// <summary>Where a piece's chest will be in <paramref name="seconds"/> going as it goes now, across the ground only (a
        /// jump's rise and fall is left to the flight's homing), at most <paramref name="most"/> m ahead.</summary>
        static Vector3 LeadChest(RagdollPawn other, float seconds, float most)
        {
            Vector3 chest = other.bodies[(int)BodyId.Chest].position;
            Vector3 v = Flat(other.bodies[0].linearVelocity) * Mathf.Max(0f, seconds);
            return chest + Vector3.ClampMagnitude(v, most);
        }
    }
}
