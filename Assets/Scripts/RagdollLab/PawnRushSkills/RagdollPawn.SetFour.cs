using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The set 4판, round 1 (Docs/Skills/PAWN_RUSH_SET4_ROUND1.md; the user 11-26: "이 게임은 웃긴 게임이라고. 래그돌 물리
    /// 기반의, 체스 컨셉의." and "뭐가됐던 웃긴 상황을 만들어낼수 있는게 첫번째 고려사항이여야 하고"). The first bundle (가),
    /// eleven skills, each on one key (its slot's), the piece walking and running meanwhile unless it says otherwise:
    ///
    ///   폰    앙파상! (both feet out 0.6 s: an enemy passing close trips flat, 콰당! + "홀리 헬!"), 벽돌 (a brick over the aimed
    ///         enemy's head drops after 0.6 s: 헤롱헤롱), 구덩이 (a pit just behind: the first enemy in is stuck to the waist)
    ///   나이트 포크! (a leap to the aim point; two enemies near the landing knock heads, one is stomped: 헤롱헤롱),
    ///         뒷발차기 (the kick as it was, but a bang and 헤롱헤롱: RagdollPawn.BookSkills.cs)
    ///   비숍  성수병 (a bottle to the aim point, 15 m: the puddle makes 미끌미끌), 설교 (a little bishop on the aimed
    ///         enemy's shoulder: 지침)
    ///   룩    직진! (a bow, then 12 m straight at 10 m/s: whoever it meets flies; a wall makes the rook 헤롱헤롱),
    ///         돌 얹기 (a wall stone set on the aimed enemy's head: 무거움)
    ///   퀸    왕관 헌납 (a crown thrown along the aim: on a head, 무거움), 무엄하다! (a breath and a shout: the enemies in
    ///         front go 쪼꼬미)
    ///
    /// The three throws (ROUND1 2장): light 2 m / 0.5 m up, bang 5 m / 2 m, boom 8 m / 3.5 m. "The aimed enemy" is the one
    /// nearest the camera's line in the skill's reach (설교, since R1138: those off to its side after the others, OffAim4); a
    /// skill that needs one does not go, and takes no cooldown, without one. No edge guard: what flies over an edge falls. The
    /// host runs it all; every PC draws it from the S4 moments (PawnRushSkillFx.SetFour.cs). Not seen in Unity by anyone yet.
    /// </summary>
    public partial class RagdollPawn
    {
        // The words in a speech bubble (SkillFxKind.S4Say's count).
        public static readonly string[] Words4 = { "", "홀리 헬!", "무엄하다!", "댕~", "체크!", "히힝!", "희생… 더 루우욱!", "승격!", "5", "4", "3", "2", "1", "!!", "푸쉬식…", "혹!" };
        public const int SayHolyHell = 1, SayInsolent = 2, SayBell = 3, SayCheck = 4, SayNeigh = 5, SayRookDive = 6, SayPromoted = 7,
                         SayFive = 8, SaySac = 13, SayFizzle = 14, SayBump = 15;

        sealed class Brick4 { public RagdollPawn aimed; public Vector3 at; public float wait, fall; public bool dropping; }
        sealed class Pit4 { public Vector3 at; public float left; }
        sealed class Water4 { public Vector3 at; public float wait, left; public bool broken; public readonly HashSet<RagdollPawn> wet = new HashSet<RagdollPawn>(); }
        sealed class Crown4 { public Vector3 from, to; public float age, flight; }
        sealed class PitOut { public RagdollPawn who; public float left; }

        readonly List<Brick4> bricks4 = new List<Brick4>();
        readonly List<Pit4> pits4 = new List<Pit4>();
        readonly List<Water4> waters4 = new List<Water4>();
        readonly List<Crown4> crowns4 = new List<Crown4>();
        readonly List<PitOut> pitOuts4 = new List<PitOut>();
        readonly HashSet<RagdollPawn> hit4 = new HashSet<RagdollPawn>();
        float forkFlight4;

        // ---------------------------------------------------------------- shared

        void Say4(RagdollPawn over, int word)
        {
            if (over == null) return;
            Fx(SkillFxKind.S4Say, over, over.bodies[(int)BodyId.Head].position + Vector3.up * 0.55f, Vector3.up, word);
        }

        /// <summary>The set's three throws (ROUND1 2장): 1 light (2 m, 0.5 m up), 2 a bang (5 m, 2 m), 3 a boom (8 m, 3.5 m) -
        /// the speed for that arc on level ground.</summary>
        Vector3 Throw4(Vector3 dir, int strength)
        {
            var s = PawnRushSkills;
            float dist = strength >= 3 ? (s != null ? s.s4BoomDist : 8f) : strength == 2 ? (s != null ? s.s4BangDist : 5f) : (s != null ? s.s4LightDist : 2f);
            float high = strength >= 3 ? (s != null ? s.s4BoomUp : 3.5f) : strength == 2 ? (s != null ? s.s4BangUp : 2f) : (s != null ? s.s4LightUp : 0.5f);
            return ThrowArc(dir, dist, high);
        }

        /// <summary>The speed of a throw <paramref name="dist"/> metres along <paramref name="dir"/> on level ground, peaking
        /// <paramref name="high"/> metres up (a skill's own throw, R965).</summary>
        Vector3 ThrowArc(Vector3 dir, float dist, float high)
        {
            float g = Mathf.Max(0.01f, -Physics.gravity.y);
            float vy = Mathf.Sqrt(2f * g * Mathf.Max(0.05f, high));
            float air = 2f * vy / g;
            return FlatDir(dir) * (dist / air) + Vector3.up * vy;
        }

        /// <summary>A hit of the set: thrown (0 for none) - it falls the way ragdolls fall - then a hindrance, with the comic
        /// smack on every screen.</summary>
        string Hit4(RagdollPawn e, Vector3 dir, int strength, Cc4 kind, float seconds, string cause, int count = 1)
        {
            if (e == null) return "-";
            string result = strength > 0 ? SkillHit(e, Throw4(dir, strength), true, cause) : "-";
            if (kind != Cc4.None) e.GiveCc(kind, seconds, this);
            Fx(SkillFxKind.S3Hit, e, e.LassoBelly, FlatDir(dir), count);
            return result;
        }

        /// <summary>"The aimed enemy": in reach (and within <paramref name="frontDeg"/> of the camera's way, in sight of the
        /// head if <paramref name="sight"/>, its feet no more than <paramref name="above"/> over ours), the one nearest the
        /// camera's line from the head. R1137 (S1): with a <paramref name="picture"/> (the skill's name, for the log), online:
        /// when its player's screen gave another one (RagdollPawn.SkillLag.cs), the one of the two that was the nearer to that
        /// line there - the screen's only if it is still about there, in reach and in sight. R1138 (S29): with
        /// <paramref name="aside"/> (설교, 히힝!) those off to that line's side come after the others (OffAim4), in the picture
        /// as well.</summary>
        RagdollPawn AimedFoe4(float reach, float frontDeg = 360f, bool sight = false, float above = float.PositiveInfinity, bool chestSight = false, string picture = null, bool aside = false)
        {
            var now = LookNow4();
            var here = AimedFoe4(false, now, reach, frontDeg, sight, above, chestSight, aside);
            if (picture == null || !SeenSelf4(out var was)) return here;
            var seen = AimedFoe4(true, was, reach, frontDeg, sight, above, chestSight, aside);
            if (seen == here || !SeenOn4(seen, out var then) || !Stayed4(seen, then)) return here;
            if (SeenOn4(here, out var other) && Off4(was, other, aside) < Off4(was, then, aside)) return here;
            var it = seen.LookNow4();
            if (Flat(it.chest - now.hips).magnitude > reach + SkillLag.FartherNow || !Sees4(now, it, sight, chestSight)) return here;
            SeenNote4(picture, seen);
            return seen;
        }

        /// <summary>How far off the camera's line from the head one is (m; one behind it last).</summary>
        float OffLine4(in Look4 me, in Look4 it)
        {
            Vector3 aim = AimRay(), rel = it.chest - me.head;
            float along = Vector3.Dot(rel, aim);
            return (rel - aim * along).magnitude + (along < 0f ? 3f - along : 0.03f * along);
        }

        /// <summary>R1138 (S29): OffLine4, with those who stand off to the side after the others. The camera looks 15 degrees
        /// down, so its line from the head is under the floor a few metres out, and one far off in the middle of the screen lost
        /// to one near by at the side. So first how far to the side one is, its height left out (as 대각선 공격 and 힘세지기's
        /// lift do): degrees across the screen, the camera 6 m back as usual. Not from one line: from the strip between the
        /// body's own way and the middle of the screen, 0.45 m to its right (OrbitCamera), half a body wider on both sides.
        /// Whoever is in it is 0 off, and the old line picks among them: by an angle at the body one near by in the middle of
        /// the screen would lose to whoever stands far behind it. One behind the body: last.</summary>
        float OffAim4(in Look4 me, in Look4 it)
        {
            Vector3 way = AimFlat(), to = Flat(it.chest - me.hips);
            float ahead = Vector3.Dot(to, way), right = Vector3.Dot(to, Vector3.Cross(Vector3.up, way));
            float off = Mathf.Max(0f, Mathf.Abs(right - 0.225f) - 0.425f);   // (m, from the strip: -0.2 to 0.65)
            return Mathf.Atan2(off, ahead + 6f) * Mathf.Rad2Deg + (ahead < 0f ? 180f : 0f) + 0.2f * OffLine4(me, it);
        }

        /// <summary>By OffAim4 with <paramref name="aside"/> (R1138), but not from about 40 degrees down: there the far ones of 설교's
        /// 20 m are off the top of the screen, and one in plain view by the bishop lost to them; the old line, as it was.</summary>
        float Off4(in Look4 me, in Look4 it, bool aside) => aside && AimRay().y > -0.64f ? OffAim4(me, it) : OffLine4(me, it);

        /// <summary>Nothing solid between the two heads (<paramref name="sight"/>), the two chests (<paramref name="chestSight"/>;
        /// R1034, skill priority §4-2: as the hits are judged).</summary>
        bool Sees4(in Look4 me, in Look4 it, bool sight, bool chestSight)
        {
            if (sight)
            {
                Vector3 to = it.head - me.head;
                if (SolidRay(me.head, to.normalized, Mathf.Max(0f, to.magnitude - 0.3f), out _)) return false;
            }
            return !chestSight || InSight4(me.chest, it.chest);
        }

        RagdollPawn AimedFoe4(bool seen, in Look4 me, float reach, float frontDeg, bool sight, float above, bool chestSight, bool aside)
        {
            Vector3 way = FlatDir(AimRay());
            float feetY = FeetPoint.y;
            RagdollPawn best = null;
            float bestScore = float.MaxValue;
            foreach (var o in All)
            {
                if (!UltFoe(o)) continue;
                if (o.FeetPoint.y > feetY + above) continue;
                if (!LookAt4(o, seen, out var it)) continue;
                Vector3 flat = Flat(it.chest - me.hips);
                if (flat.magnitude > reach) continue;
                if (frontDeg < 359f && flat.sqrMagnitude > 0.01f && Vector3.Angle(way, flat) > frontDeg * 0.5f) continue;
                if (!Sees4(me, it, sight, chestSight)) continue;
                float score = Off4(me, it, aside);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = o;
                }
            }
            return best;
        }

        /// <summary>Where the camera's line meets the floor, no farther than <paramref name="reach"/> from the feet (flat).
        /// R1034 (skill priority §4-7): <paramref name="offWalls"/> (the holy water's puddle) - never on a rook wall's top
        /// or in it: brought back toward the thrower a quarter metre at a time, to the floor before the wall's face.</summary>
        Vector3 AimFloor4(float reach, bool offWalls = false)
        {
            Vector3 feet = FeetPoint, p = AimPoint(reach + 20f);
            Vector3 flat = Flat(p - feet);
            if (flat.magnitude > reach) p = feet + flat.normalized * reach + Vector3.up * (p.y - feet.y);
            Vector3 floor = FloorUnder4(p, feet.y);
            if (!offWalls) return floor;
            Vector3 back = FlatDir(feet - p, Vector3.zero);
            for (int i = 0; i < 80 && OnWall4(floor) && Flat(p - feet).magnitude > 0.3f; i++)
            {
                p += back * 0.25f;
                floor = FloorUnder4(p, feet.y);
            }
            return floor;
        }

        Vector3 FloorUnder4(Vector3 p, float feetY) =>
            SolidRay(p + Vector3.up * 2f, Vector3.down, 8f, out var hit) ? hit.point : new Vector3(p.x, feetY, p.z);

        void SkipNoTarget4(string what)
        {
            SkillDetail = Loc.F("{0}: 겨눈 적이 없습니다", Loc.T(what));
            Fx(SkillFxKind.SkillFail, null, FeetPoint, AimFlat(), (int)piece);
        }

        // ---------------------------------------------------------------- 폰

        void UpdateTrip4(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || !CanStartSkill()) break;
                    SkillUses++;
                    hit4.Clear();
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    planDir = FlatDir(facing);
                    SkillDetail = "앙파상! 양옆으로 발 쭉";
                    Fx(SkillFxKind.S4Trip, null, FeetPoint, planDir, 0, s.tripWindow);
                    break;
                case PlanPhase.Active:
                {
                    planTime += dt;
                    Vector3 me = bodies[0].position, right = Vector3.Cross(Vector3.up, FlatDir(facing));
                    foreach (var o in All)
                    {
                        if (!UltFoe(o) || hit4.Contains(o)) continue;
                        Vector3 off = Flat(o.bodies[0].position - me);
                        float d = off.magnitude;
                        if (d > s.tripReach || d < 0.15f || Mathf.Abs(o.bodies[0].position.y - me.y) > 1.2f) continue;
                        if (Mathf.Min(Vector3.Angle(off, right), Vector3.Angle(off, -right)) > s.tripCone * 0.5f) continue;
                        hit4.Add(o);
                        // Over the foot, on its face, the way it was going.
                        Vector3 going = Flat(o.bodies[0].linearVelocity);
                        Vector3 way = going.sqrMagnitude > 0.5f ? going.normalized : FlatDir(off);
                        SkillHit(o, way * 2.5f + Vector3.up * 0.5f, true, "앙파상!", false, s.tripFlop);
                        o.GiveCc(Cc4.Flop, s.tripFlop, this);
                        Say4(o, SayHolyHell);
                        Fx(SkillFxKind.S4Trip, o, o.FeetPoint, way, 1);
                        Fx(SkillFxKind.S3Hit, o, o.FeetPoint + Vector3.up * 0.3f, way, hit4.Count);
                        SkillDetail = $"앙파상! {o.DisplayName} 콰당!";
                    }
                    if (planTime >= s.tripWindow)
                    {
                        EndPlanSkill();
                        StartCooldown(SetFourCooldown(PawnRushSkillIds.Trip4, s));
                    }
                    break;
                }
            }
        }

        void UpdateBrick(PawnRushSkillParams s, bool press, float dt)
        {
            if (planPhase != PlanPhase.None || !press || !CanStartSkill(true)) return;
            var aimed = AimedFoe4(s.brickRange);
            if (aimed == null)
            {
                SkipNoTarget4("벽돌");
                return;
            }
            SkillUses++;
            Vector3 at = aimed.bodies[(int)BodyId.Head].position + Vector3.up * s.brickHigh;
            bricks4.Add(new Brick4 { aimed = aimed, at = at, wait = s.brickDelay });
            Fx(SkillFxKind.S4Brick, aimed, at, Vector3.down, 0, s.brickDelay);
            SkillDetail = $"벽돌 → {aimed.DisplayName}";
            StartCooldown(SetFourCooldown(PawnRushSkillIds.Brick, s));
        }

        void UpdatePit(PawnRushSkillParams s, bool press, float dt)
        {
            if (planPhase != PlanPhase.None || !press || !CanStartSkill()) return;
            SkillUses++;
            Vector3 at = FeetPoint - FlatDir(facing) * s.pitBack;
            if (SolidRay(at + Vector3.up * 1f, Vector3.down, 3f, out var hit)) at = hit.point;
            pits4.Add(new Pit4 { at = at, left = s.pitSeconds });
            Fx(SkillFxKind.S4Pit, null, at, Vector3.up, 0, s.pitSeconds);
            SkillDetail = "구덩이 (뒤에)";
            StartCooldown(SetFourCooldown(PawnRushSkillIds.Pit, s));
        }

        // ---------------------------------------------------------------- 나이트

        void UpdateForkBonk(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                {
                    if (!press || !CanStartSkill()) break;
                    // USER_SKILLS 9.1 (the movement rule): only onto the head of the aimed enemy within forkRange, its feet no
                    // more than jyMarkAbove over ours (as 점프&밟기); none, and it does not go (no cooldown).
                    var onto = AimedFoe4(s.forkRange, 360f, false, s.jyMarkAbove);
                    if (onto == null)
                    {
                        SkipNoTarget4("포크!");
                        break;
                    }
                    SkillUses++;
                    planTarget = onto;
                    Vector3 from = FeetPoint, to = onto.bodies[(int)BodyId.Head].position + Vector3.up * 0.2f;
                    planPoint = to;
                    planDir = FlatDir(to - from);
                    forkFlight4 = LeapTo4(to, s.forkHigh);
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    SkillDetail = "포크! 뛰어오름";
                    Fx(SkillFxKind.S4Leap, null, from, planDir, 0, forkFlight4, to);
                    break;
                }
                case PlanPhase.Active:
                    planTime += dt;
                    if ((planTime > 0.25f && Grounded) || planTime > forkFlight4 + 0.8f)
                    {
                        ForkLand4(s);
                        planPhase = PlanPhase.Recovery;
                        planTime = 0f;
                    }
                    break;
                case PlanPhase.Recovery:
                    planTime += dt;
                    if (planTime >= 0.3f)
                    {
                        EndPlanSkill();
                        StartCooldown(SetFourCooldown(PawnRushSkillIds.ForkBonk, s));
                    }
                    break;
            }
        }

        /// <summary>A thrown arc from the feet to <paramref name="to"/>, its top <paramref name="high"/> over the higher end;
        /// returns its time.</summary>
        float LeapTo4(Vector3 to, float high)
        {
            Vector3 from = FeetPoint;
            float g = Mathf.Max(0.01f, -Physics.gravity.y);
            float top = Mathf.Max(from.y, to.y) + Mathf.Max(0.3f, high);
            float vy = Mathf.Sqrt(2f * g * (top - from.y));
            float t = vy / g + Mathf.Sqrt(2f * Mathf.Max(0.01f, top - to.y) / g);
            Vector3 flat = Flat(to - from);
            Launch(flat / Mathf.Max(0.1f, t) + Vector3.up * vy);
            return t;
        }

        void ForkLand4(PawnRushSkillParams s)
        {
            Vector3 feet = FeetPoint;
            RagdollPawn a = null, b = null;
            float da = float.MaxValue, db = float.MaxValue;
            foreach (var o in All)
            {
                if (!UltFoe(o)) continue;
                float d = Flat(o.bodies[0].position - feet).magnitude;
                if (d > s.forkReach || Mathf.Abs(o.bodies[0].position.y - bodies[0].position.y) > 1.5f) continue;
                if (d < da) { b = a; db = da; a = o; da = d; }
                else if (d < db) { b = o; db = d; }
            }
            Fx(SkillFxKind.KnightLand, null, feet, planDir, 0, 0.5f);
            if (a != null && b != null)
            {
                // Two: their heads knocked together - each flung at the other.
                Vector3 ha = a.bodies[(int)BodyId.Head].position, hb = b.bodies[(int)BodyId.Head].position, mid = (ha + hb) * 0.5f;
                a.AddVelocity(FlatDir(hb - ha) * 4f + Vector3.up * 1f);
                b.AddVelocity(FlatDir(ha - hb) * 4f + Vector3.up * 1f);
                a.GiveCc(Cc4.Dizzy, s.forkDizzyTwo, this);
                b.GiveCc(Cc4.Dizzy, s.forkDizzyTwo, this);
                Fx(SkillFxKind.S4Bonk, a, mid, Vector3.up, 2, 0f, hb);
                SkillDetail = $"포크! {a.DisplayName} · {b.DisplayName} 박치기";
            }
            else if (a != null)
            {
                // One: its head stomped.
                SkillHit(a, Vector3.down * 2f + FlatDir(a.bodies[0].position - feet) * 1.5f, false, "포크! 밟기");
                a.GiveCc(Cc4.Dizzy, s.forkDizzyOne, this);
                Fx(SkillFxKind.S4Bonk, a, a.bodies[(int)BodyId.Head].position, Vector3.up, 1);
                SkillDetail = $"포크! {a.DisplayName} 밟기";
            }
            else SkillDetail = "포크! 아무도 없음";
        }

        // ---------------------------------------------------------------- 비숍

        void UpdateHolyWater4(PawnRushSkillParams s, bool press, float dt)
        {
            if (planPhase != PlanPhase.None || !press || !CanStartSkill(true)) return;
            SkillUses++;
            Vector3 from = Chest + Vector3.up * 0.4f, to = AimFloor4(s.water4Range, true);   // (R1034: not on a wall's top)
            waters4.Add(new Water4 { at = to, wait = s.water4Flight, left = s.water4Seconds });
            Fx(SkillFxKind.S3WaterThrow, null, from, FlatDir(to - from), 0, s.water4Flight, to);
            SkillDetail = Loc.T("성수병");
            StartCooldown(SetFourCooldown(PawnRushSkillIds.HolyWater4, s));
        }

        void UpdateSermon(PawnRushSkillParams s, bool press, float dt)
        {
            if (planPhase != PlanPhase.None || !press || !CanStartSkill(true)) return;
            var aimed = AimedFoe4(s.sermonRange, 360f, true, picture: "설교", aside: true);
            if (aimed == null)
            {
                SkipNoTarget4("설교");
                return;
            }
            SkillUses++;
            if (!aimed.GiveCc(Cc4.Tired, s.sermonTired, this))
            {
                // No shoulder puppet or false success when a higher-priority state rejected the sermon.
                SkillDetail = "설교 (효과 없음)";
                StartCooldown(SetFourCooldown(PawnRushSkillIds.Sermon, s));
                return;
            }
            Fx(SkillFxKind.S4Sermon, aimed, Chest + Vector3.up * 0.4f, FlatDir(aimed.bodies[0].position - bodies[0].position), 0, s.sermonTired);
            SkillDetail = $"설교 → {aimed.DisplayName} 지침";
            StartCooldown(SetFourCooldown(PawnRushSkillIds.Sermon, s));
        }

        // ---------------------------------------------------------------- 룩

        void UpdateCharge4(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || !CanStartSkill()) break;
                    SkillUses++;
                    hit4.Clear();
                    planDir = FlatDir(facing);   // the way it faced when the key went: no turning after
                    planPhase = PlanPhase.Windup;
                    planTime = 0f;
                    SkillDetail = "직진! (고개 숙임)";
                    Fx(SkillFxKind.S4Charge, null, FeetPoint, planDir, 0, s.charge4Bow);
                    break;
                case PlanPhase.Windup:
                    planTime += dt;
                    if (planTime < s.charge4Bow) break;
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    skillDir = planDir;
                    dashBase = s.charge4Speed;
                    SkillDetail = "직진!";
                    Fx(SkillFxKind.S4Charge, null, FeetPoint, planDir, 1, s.charge4Dist / Mathf.Max(1f, s.charge4Speed));
                    break;
                case PlanPhase.Active:
                {
                    planTime += dt;
                    skillDir = planDir;
                    dashBase = s.charge4Speed;
                    // USER_SKILLS 9.3: the floor ends ahead - it stops on the brink, teetering.
                    if (EdgeAhead4(planDir, 0.7f))
                    {
                        Teeter4(planDir);
                        SkillDetail = "직진! 낭떠러지 앞 (어, 어, 어!)";
                        planPhase = PlanPhase.Recovery;
                        planTime = 0f;
                        break;
                    }
                    DriveDash(dt);
                    Vector3 chest = Chest;
                    // A wall ahead: it stops dead and sees stars.
                    if (SolidRay(chest, planDir, 0.75f, out var wall) && Vector3.Dot(wall.normal, -planDir) > 0.5f)
                    {
                        HaltDash();
                        GiveCc(Cc4.Dizzy, s.charge4WallDizzy, null);
                        Fx(SkillFxKind.S4Charge, null, wall.point, planDir, 2);
                        SkillDetail = "직진! 벽에 쾅 (헤롱헤롱)";
                        planPhase = PlanPhase.Recovery;
                        planTime = 0f;
                        break;
                    }
                    foreach (var o in All)
                    {
                        if (!UltFoe(o) || hit4.Contains(o)) continue;
                        Vector3 off = o.bodies[(int)BodyId.Chest].position - chest;
                        if (Flat(off).magnitude > s.charge4Reach || Mathf.Abs(off.y) > 1.3f) continue;
                        hit4.Add(o);
                        // Bowled over ahead and to its side.
                        Vector3 side = Vector3.Cross(Vector3.up, planDir);
                        float sign = Vector3.Dot(Flat(off), side) >= 0f ? 1f : -1f;
                        Hit4(o, planDir + side * sign * 0.8f, 2, Cc4.None, 0f, "직진!", hit4.Count);
                    }
                    if (planTime * s.charge4Speed >= s.charge4Dist)
                    {
                        // (9.1: the charge's speed goes with it - none carried on.)
                        HaltDash();
                        Vector3 own = Flat(bodies[0].linearVelocity) - carryVel;
                        float on = Vector3.Dot(own, planDir);
                        if (on > 0f) AddVelocity(-planDir * on);
                        Fx(SkillFxKind.S4Charge, null, FeetPoint, planDir, 3);
                        planPhase = PlanPhase.Recovery;
                        planTime = 0f;
                    }
                    break;
                }
                case PlanPhase.Recovery:
                    planTime += dt;
                    if (planTime >= (teeter4 ? s.teeterTime : 0.25f))
                    {
                        teeter4 = false;
                        EndPlanSkill();
                        StartCooldown(SetFourCooldown(PawnRushSkillIds.Charge4, s));
                    }
                    break;
            }
        }

        void UpdateStoneCap(PawnRushSkillParams s, bool press, float dt)
        {
            if (planPhase != PlanPhase.None || !press || !CanStartSkill(true)) return;
            var aimed = AimedFoe4(s.capRange, 140f);
            if (aimed == null)
            {
                SkipNoTarget4("돌 얹기");
                return;
            }
            SkillUses++;
            aimed.GiveCc(Cc4.Heavy, s.capHeavy, this);
            Fx(SkillFxKind.S4Cap, aimed, aimed.bodies[(int)BodyId.Head].position, Vector3.down, 0, s.capHeavy);
            SkillDetail = $"돌 얹기 → {aimed.DisplayName} 무거움";
            StartCooldown(SetFourCooldown(PawnRushSkillIds.StoneCap, s));
        }

        // ---------------------------------------------------------------- 퀸

        void UpdateCrownToss(PawnRushSkillParams s, bool press, float dt)
        {
            if (planPhase != PlanPhase.None || !press || !CanStartSkill(true)) return;
            SkillUses++;
            // Lobbed the way it aims: onto the head of the enemy nearest the aim in front (it can still step out from
            // under it), else down where the aim meets the floor - never sailing the whole 12 m over a near one's head.
            Vector3 from = Chest + Vector3.up * 0.5f;
            var aimed = AimedFoe4(s.crownRange, 60f);
            Vector3 to = aimed != null ? aimed.bodies[(int)BodyId.Head].position + Vector3.up * 0.15f : AimFloor4(s.crownRange) + Vector3.up * 0.3f;
            float flight = s.crownFlight * Mathf.Clamp(Vector3.Distance(from, to) / Mathf.Max(1f, s.crownRange), 0.35f, 1f);
            crowns4.Add(new Crown4 { from = from, to = to, flight = flight });
            Fx(SkillFxKind.S4Crown, null, from, FlatDir(to - from), 0, flight, to);
            SkillDetail = aimed != null ? $"왕관 헌납 → {aimed.DisplayName}" : "왕관 헌납";
            StartCooldown(SetFourCooldown(PawnRushSkillIds.CrownToss, s));
        }

        /// <summary>Where a thrown crown is at <paramref name="t"/> (0..1) of its flight: a lob over the line, higher the
        /// farther it goes (0.25 to 1.2 m).</summary>
        public static Vector3 CrownArc(Vector3 from, Vector3 to, float t) =>
            Vector3.Lerp(from, to, t) + Vector3.up * (4f * Mathf.Clamp(0.15f * Vector3.Distance(from, to), 0.25f, 1.2f) * t * (1f - t));

        /// <summary>R1234 (user 12-30: "상대가 다이빙이나 넘어져 있을 때 쪼고미가 안됨"): who the shout makes small - an enemy on its
        /// feet, in a dive, down or getting up alike. The rest as every skill's: not a guarded one, one in the water, or one an
        /// ultimate spares. (Down, it goes small where it lies: GiveCc knows no state, FunInsolentPop4 pops only one standing.)</summary>
        bool ShoutFoe4(RagdollPawn o) => o != null && o != this && IsEnemyOf(o) && !o.SkillUntargetable && !o.Floating && !UltSpared(o);

        void UpdateInsolent(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || !CanStartSkill()) break;
                    SkillUses++;
                    planPhase = PlanPhase.Windup;
                    planTime = 0f;
                    SkillDetail = Loc.T("무엄하다!");
                    Fx(SkillFxKind.S4Shout, null, Chest, FlatDir(facing), 0, s.shoutBreath);
                    break;
                case PlanPhase.Windup:
                {
                    planTime += dt;
                    if (planTime < s.shoutBreath) break;
                    Vector3 me = bodies[0].position, way = FlatDir(facing);
                    int n = 0;
                    foreach (var o in All)
                    {
                        if (!ShoutFoe4(o)) continue;
                        Vector3 off = Flat(o.bodies[0].position - me);
                        if (off.magnitude > s.shoutRange || (off.sqrMagnitude > 0.01f && Vector3.Angle(way, off) > s.shoutCone * 0.5f)) continue;
                        // R1034 (skill priority §4-2, B8): a wall between (not its own team's) or another floor - or one high
                        // in a jump - keeps the shout off.
                        if (Mathf.Abs(o.bodies[0].position.y - me.y) > s.shoutHigh || !InSightBody4(o)) continue;   // (R1234: wholly behind it)
                        if (!o.GiveCc(Cc4.Tiny, s.ShoutSeconds, this)) continue;   // (a stronger state on it: not taken, §4-4)
                        FunInsolentPop4(s, o, off);   // 12-05 fun test: 뿅 back 1 m, a teeter at an edge instead (RagdollPawn.FunQueenRook.cs)
                        n++;
                    }
                    Fx(SkillFxKind.S4Shout, null, Chest, way, 1, s.shoutRange);
                    Say4(this, SayInsolent);
                    SkillDetail = n > 0 ? Loc.F("무엄하다! {0}명이 작아졌습니다", n) : Loc.T("무엄하다! 맞은 적이 없습니다");
                    planPhase = PlanPhase.Recovery;
                    planTime = 0f;
                    break;
                }
                case PlanPhase.Recovery:
                    planTime += dt;
                    if (planTime >= 0.35f)
                    {
                        EndPlanSkill();
                        StartCooldown(SetFourCooldown(PawnRushSkillIds.Insolent, s));
                    }
                    break;
            }
        }

        // ---------------------------------------------------------------- keys and cooldowns

        /// <summary>Before the run (PlanKeys): what these skills let the keys do in their phases.</summary>
        void SetFourKeys()
        {
            if (Returning4)
            {
                // On its way back (USER_SKILLS 9.2): no keys at all.
                input.move = Vector3.zero;
                input.jump = false;
                input.sprint = false;
                input.shove = false;
                input.shoveHeld = false;
                input.grab = false;
                input.ability = input.ability2 = input.ability3 = false;
                return;
            }
            StepFeelAfterKeys();   // the pawn's steps' speed left on: a jump or a dive off it no faster than a sprint (RagdollPawn.PawnStepFeel.cs)
            KnightRushKeys();      // R1253: the knight's leap, its rage and what follows (RagdollPawn.KnightRush.cs)
            RookBuildKeys();       // R1260: the rook's build mode: both clicks are the builder's (RagdollPawn.RookBuild.cs)
            if (planPhase == PlanPhase.None) return;
            switch (activeSkill)
            {
                case PawnRushSkillIds.Charge4:
                    // Head down, then straight: no turning, no jump, no dive.
                    input.move = planPhase == PlanPhase.Active ? planDir : Vector3.zero;
                    input.jump = false;
                    input.sprint = false;
                    input.shove = false;
                    input.shoveHeld = false;
                    break;
                case PawnRushSkillIds.ForkBonk:
                    if (planPhase != PlanPhase.Active) break;
                    input.jump = false;
                    input.shove = false;
                    input.shoveHeld = false;
                    break;
                default:
                    SetFourBKeys();   // bundle 나 (RagdollPawn.SetFourB.cs)
                    SetFourCKeys();   // bundle 다 (RagdollPawn.SetFourC.cs)
                    SetFourJYKeys();  // the user's own (RagdollPawn.SetFourJY.cs)
                    QueenBladeKeys(); // the queen's greatsword (RagdollPawn.QueenBlade.cs)
                    break;
            }
        }

        /// <summary>The cooldown of the skill's grade (PawnRushSkillIds.Grade4: 초급 6 s, 중급 12 s, 상급 30 s).</summary>
        static float SetFourCooldown(int id, PawnRushSkillParams s)
        {
            // R1253: the knight's two have their own (KnightRushFeel).
            if (id == PawnRushSkillIds.KnightLeap) return KnightRushFeel.Cooldown;
            if (id == PawnRushSkillIds.KnightRage) return KnightRushFeel.RageCooldown;
            if (id == PawnRushSkillIds.KnightHops) return KnightRideFeel.HopCooldown;
            if (id == PawnRushSkillIds.KnightRide) return KnightRideFeel.RideCooldown;
            if (id == PawnRushSkillIds.RookBuild) return RookBuildFeel.Cooldown;   // R1260
            int grade = PawnRushSkillIds.Grade4(id);
            return grade >= 3 ? s.s4High : grade == 2 ? s.s4Mid : s.s4Basic;
        }

        // ---------------------------------------------------------------- the things left in the world (every step)

        /// <summary>The host's, every step: bricks dropping, pits waiting, holy water breaking into puddles, crowns
        /// flying, pieces popping out of a pit.</summary>
        void UpdateSetFourStates(PawnRushSkillParams s, float dt)
        {
            if (NetworkPuppet || s == null) return;
            StepReturn4(s, dt);            // the way back of the three that go far (RagdollPawn.SetFourFix.cs)
            UpdatePrayerStates(s, dt);     // R1251: a bishop's prayer cut off, what he drew running out (RagdollPawn.Prayer.cs)
            UpdateSetFourBStates(s, dt);   // bundle 나's (RagdollPawn.SetFourB.cs)
            UpdateSetFourCStates(s, dt);   // bundle 다's (RagdollPawn.SetFourC.cs)
            UpdateSetFourJYStates(s, dt);  // the user's own (RagdollPawn.SetFourJY*.cs)
            StepKnightRush(s, dt);         // R1253: the knight's rage, its end, the leap's leavings (RagdollPawn.KnightRush.cs)
            StepRookBuild(s, dt);          // R1260: the rook's build mode running out (RagdollPawn.RookBuild.cs)
            if (bricks4.Count == 0 && pits4.Count == 0 && waters4.Count == 0 && crowns4.Count == 0 && pitOuts4.Count == 0) return;
            for (int i = bricks4.Count - 1; i >= 0; i--)
            {
                var b = bricks4[i];
                if (!b.dropping)
                {
                    b.wait -= dt;
                    if (b.wait <= 0f) b.dropping = true;
                    continue;
                }
                b.fall += dt;
                if (b.fall < s.brickFall) continue;
                // Down: whoever stands under it now gets it on the head.
                RagdollPawn under = null;
                float best = s.brickHit;
                foreach (var o in All)
                {
                    if (!UltFoe(o)) continue;
                    float d = Flat(o.bodies[0].position - b.at).magnitude;
                    if (d <= best) { best = d; under = o; }
                }
                if (under != null)
                {
                    under.GiveCc(Cc4.Dizzy, s.brickDizzy, this);
                    Fx(SkillFxKind.S4Brick, under, under.bodies[(int)BodyId.Head].position, Vector3.down, 1);
                    Fx(SkillFxKind.S3Hit, under, under.bodies[(int)BodyId.Head].position, Vector3.down, 1);
                    Say4(under, SayBump);
                }
                else
                {
                    Vector3 floor = SolidRay(b.at, Vector3.down, 12f, out var hit) ? hit.point : b.at - Vector3.up * s.brickHigh;
                    Fx(SkillFxKind.S4Brick, null, floor, Vector3.down, 2);
                }
                bricks4.RemoveAt(i);
            }
            for (int i = pits4.Count - 1; i >= 0; i--)
            {
                var p = pits4[i];
                p.left -= dt;
                RagdollPawn caught = null;
                if (p.left > 0f)
                    foreach (var o in All)
                    {
                        if (!UltFoe(o) || o.CurrentCc == Cc4.BoundRoot) continue;
                        Vector3 feet = o.FeetPoint;
                        if (Flat(feet - p.at).magnitude > s.pitSize * 0.5f || Mathf.Abs(feet.y - p.at.y) > 0.45f) continue;
                        caught = o;
                        break;
                    }
                if (caught != null)
                {
                    caught.GiveCc(Cc4.BoundRoot, s.pitHold, this, p.at);
                    Fx(SkillFxKind.S4Pit, caught, p.at, Vector3.up, 1, s.pitHold);
                    pitOuts4.Add(new PitOut { who = caught, left = s.pitHold });
                    pits4.RemoveAt(i);
                    continue;
                }
                if (p.left <= 0f)
                {
                    Fx(SkillFxKind.S4Pit, null, p.at, Vector3.up, 2);
                    pits4.RemoveAt(i);
                }
            }
            for (int i = pitOuts4.Count - 1; i >= 0; i--)
            {
                var o = pitOuts4[i];
                o.left -= dt;
                if (o.left > 0f) continue;
                if (o.who != null && o.who.State == PawnState.Active) o.who.AddVelocity(Vector3.up * s.pitPop);   // out it pops
                pitOuts4.RemoveAt(i);
            }
            for (int i = waters4.Count - 1; i >= 0; i--)
            {
                var w = waters4[i];
                if (!w.broken)
                {
                    w.wait -= dt;
                    if (w.wait > 0f) continue;
                    w.broken = true;
                    Fx(SkillFxKind.S4Puddle, null, w.at, Vector3.up, (int)Team + 1, s.water4Size * 0.5f);
                }
                w.left -= dt;
                if (w.left <= 0f)
                {
                    waters4.RemoveAt(i);
                    continue;
                }
                foreach (var o in All)
                {
                    if (!UltFoe(o) || !o.Grounded || w.wet.Contains(o)) continue;
                    if (Flat(o.FeetPoint - w.at).magnitude > s.water4Size * 0.5f || Mathf.Abs(o.FeetPoint.y - w.at.y) > 0.6f) continue;
                    // R965 (the team's meeting: "설치기 느낌으로 지침 효과"): a trap laid on the floor - each enemy that steps in
                    // is 지침 once (the puddle stays for the next). R1034 (skill priority B2): the once is spent only on one it
                    // took - a frozen piece, or one with a stronger state on it, is not counted (wet once that is over).
                    // (12-05 fun test: slide, sit, 미끌미끌 - RagdollPawn.FunNumbers.cs)
                    if (!FunPuddleStep(o, w.at) && !o.GiveCc(Cc4.Tired, s.water4Tired, this)) continue;
                    w.wet.Add(o);
                    Fx(SkillFxKind.S3Slip, o, o.FeetPoint, Flat(o.bodies[0].linearVelocity));
                }
            }
            for (int i = crowns4.Count - 1; i >= 0; i--)
            {
                var c = crowns4[i];
                c.age += dt;
                float t = Mathf.Clamp01(c.age / Mathf.Max(0.05f, c.flight));
                Vector3 at = CrownArc(c.from, c.to, t);
                RagdollPawn struck = null;
                foreach (var o in All)
                {
                    if (!UltFoe(o)) continue;
                    if ((o.bodies[(int)BodyId.Head].position - at).magnitude <= s.crownHit || (o.bodies[(int)BodyId.Chest].position - at).magnitude <= s.crownHit)
                    {
                        struck = o;
                        break;
                    }
                }
                if (struck != null)
                {
                    struck.GiveCc(Cc4.Heavy, s.crownHeavy, this);
                    Fx(SkillFxKind.S4Crown, struck, struck.bodies[(int)BodyId.Head].position, FlatDir(c.to - c.from), 1, s.crownHeavy);
                    crowns4.RemoveAt(i);
                    continue;
                }
                if (t >= 1f)
                {
                    Fx(SkillFxKind.S4Crown, null, at, FlatDir(c.to - c.from), 2);
                    crowns4.RemoveAt(i);
                }
            }
        }

        /// <summary>R1134: this PC stops running the piece (another is the host): what it had laid on the course goes with the
        /// role. The new host knows nothing of it; its seconds stood still here, and what was left of them ran on, seen by
        /// nobody, once the role came back.</summary>
        void DropLaid()
        {
            bricks4.Clear();
            pits4.Clear();
            waters4.Clear();
            crowns4.Clear();
            pitOuts4.Clear();
            poison4 = null;
            marchers4.Clear();
            clouds4.Clear();
            smoke4.Clear();
            censerLeft4 = 0f;
            bells4.Clear();
            ramparts4.Clear();
            carpet4 = null;
        }

        void ClearSetFourStates()
        {
            CancelReturn4();   // (a reset: no way back)
            teeter4 = false;
            ClearSetFourBStates();
            ClearSetFourCStates();
            ClearSetFourJYStates();
            ClearKnightRush();   // R1253
            ClearRookBuild();    // R1260
            QbForget();
            bricks4.Clear();
            pits4.Clear();
            waters4.Clear();
            crowns4.Clear();
            pitOuts4.Clear();
            hit4.Clear();
        }
    }
}
