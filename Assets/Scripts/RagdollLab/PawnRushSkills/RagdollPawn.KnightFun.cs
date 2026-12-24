using System.Globalization;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The knight's part of Pawn Rush's first fun test (12-05, builder 3; the knobs and what each does: PawnRushKnightFun).
    /// The host's: every screen draws it from S4Return (skill 5), S4Bonk 2 and S3Kick 0 with a size.
    ///
    ///   176 포크 밟기, the way home: the floor the knight last stood on is kept every step (in the frame of what it stood on,
    ///   so a lift carries it). At the dive the print is set there (S4Return 50); after the stomp - an enemy or nobody - it
    ///   flies back onto it over ReturnSeconds (S4Return 52, 53), through everyone and untouchable (RagdollPawn.SetFourFix.cs),
    ///   snapped onto it if a wall is in the way. Without a dive it comes down where it rose, as before.
    ///   176 from the air: it rises straight from where it is (no speed across), to no higher than a cast from that floor
    ///   would; its way back is that floor.
    ///   176 the fork: the two nearest other enemies near the flattened one are flung head to head, 헤롱헤롱 (142's look).
    ///   143 in the air: no bob and no spring (no hop, no bounce ahead).
    ///   143's wind-up: the snort's seconds ride on S3Kick 0's size.
    /// </summary>
    public partial class RagdollPawn
    {
        /// <summary>S4Return's skill number for the knight's way home (1-4 are the set 4판's).</summary>
        const int KnightReturnKind = 5;

        // The floor it last stood on: where on it (in its frame and in the world), and when.
        bool knightGroundKnown, knightGroundIsPiece;
        Vector3 knightGroundWorld, knightGroundLocal;
        Transform knightGroundOn;
        Collider knightGroundCol;
        float knightGroundAt;

        // This 176's way home: set at the rise, printed at the dive.
        bool knightForkSet, knightForkAir;
        Vector3 knightForkHome;

        // The beat on the stomped one's back, then the flight home, watched for its end (a snap past a wall).
        bool knightHomePending, knightHomeWatch;
        float knightHomeAt;
        Vector3 knightHomeLast, knightHomeGoal;
        float knightRefusedAt = -9f;

        /// <summary>Every step 176 is looked at (idle, or under way; the host's): the floor it stands on, and the flight
        /// home's end.</summary>
        void KnightForkTick(PawnRushSkillParams s, float dt)
        {
            if (NetworkPuppet) return;
            KnightStepPendingHome();
            KnightWatchHome();
            if (!PawnRushKnightFun.ForkHomeOn) return;
            if (State != PawnState.Active || !Grounded || !groundFound || OuterFlying || Climbing || rope != null || Floating || Returning4) return;
            float floorNormal = s != null ? s.jyFloorNormal : 0.6f;
            if (groundNormal.y < floorNormal) return;
            if (groundCollider != knightGroundCol)
            {
                knightGroundCol = groundCollider;
                knightGroundIsPiece = groundCollider != null && groundCollider.GetComponentInParent<RagdollPawn>() != null;
            }
            if (knightGroundIsPiece) return;   // (another piece's back is no floor to go home to)
            Vector3 feet = FeetPoint;
            knightGroundWorld = feet;
            knightGroundOn = groundCollider != null ? groundCollider.transform : null;
            if (knightGroundOn != null) knightGroundLocal = knightGroundOn.InverseTransformPoint(feet);
            knightGroundAt = Time.time;
            knightGroundKnown = true;
        }

        /// <summary>The floor it last stood on, where it is now (a lift moved on).</summary>
        Vector3 KnightLastGround() => knightGroundOn != null ? knightGroundOn.TransformPoint(knightGroundLocal) : knightGroundWorld;

        /// <summary>The knight's passive "공중에서도 스킬": the slot's skill <paramref name="id"/> may start off the floor now
        /// (CanStartSkill's inAir). 176 only while its way home is short.</summary>
        bool KnightAirCast(int id)
        {
            if (!PawnRushKnightFun.AirSkillsOn || piece != PieceKind.Knight || OnFloor) return false;
            if (PawnRushSkillIds.BaseOf(SlotSkill(cdSlot)) != id) return false;
            if (id != PawnRushSkillIds.JumpStomp) return true;
            if (KnightAirForkOk(out string why, out string kv)) return true;
            if (skillCooldownLeft <= 0f && Time.time >= knightRefusedAt + 0.5f)
            {
                knightRefusedAt = Time.time;
                SkillDetail = Loc.T("땅에서 너무 멀어 밟을 수 없습니다");
                KnightLog("knight_air_refused", null, kv, $"공중 포크 밟기 안 됨 ({why})");
            }
            return false;
        }

        /// <summary>176 may go from the air now: its way home is short. Else why not, in words and in log words.</summary>
        bool KnightAirForkOk(out string why, out string kv)
        {
            why = kv = null;
            if (!PawnRushKnightFun.ForkHomeOn) { why = "돌아오기 꺼짐"; kv = "why=home_off"; return false; }
            if (!knightGroundKnown) { why = "디딘 바닥 모름"; kv = "why=no_floor"; return false; }
            float since = Time.time - knightGroundAt;
            if (since > PawnRushKnightFun.AirCastSeconds) { why = $"바닥 떠난 지 {since:0.0}초"; kv = "why=too_long s=" + F1(since); return false; }
            Vector3 home = KnightLastGround(), feet = bodies[0].position - Vector3.up * standHeight;
            if (feet.y < home.y - PawnRushKnightFun.AirCastBelow) { why = $"바닥보다 {home.y - feet.y:0.0}m 아래"; kv = "why=too_low m=" + F1(home.y - feet.y); return false; }
            float across = Flat(feet - home).magnitude;
            if (across > PawnRushKnightFun.AirCastReach) { why = $"바닥에서 옆으로 {across:0.0}m"; kv = "why=too_far m=" + F1(across); return false; }
            return true;
        }

        /// <summary>The rise (jyJumpFrom just set): where this 176 goes home to. From the air: that floor, no speed across,
        /// and the mark's heights counted from it.</summary>
        void KnightForkUp()
        {
            knightForkSet = knightForkAir = false;
            if (!PawnRushKnightFun.ForkHomeOn || NetworkPuppet) return;
            bool onPiece = groundCollider != null && groundCollider.GetComponentInParent<RagdollPawn>() != null;
            // (12-05 check: from a piece's back the floor before it is home only while it is near - not one left long ago.)
            bool nearFloor = knightGroundKnown && Flat(FeetPoint - KnightLastGround()).magnitude <= PawnRushKnightFun.AirCastReach;
            if (OnFloor && !(onPiece && nearFloor))
            {
                knightForkHome = jyJumpFrom;
                knightForkSet = true;
                KnightLog("knight_fork", null, "air=0 across=0.0 high=0.0", "포크 밟기 (땅에서)");
                return;
            }
            if (!knightGroundKnown) return;   // (in the air with no floor kept: as before)
            knightForkHome = KnightLastGround();
            knightForkSet = true;
            if (OnFloor) return;   // (on a piece's back: home is the floor before it)
            knightForkAir = true;
            Vector3 feet = bodies[0].position - Vector3.up * standHeight;
            float across = Flat(feet - knightForkHome).magnitude, high = feet.y - knightForkHome.y;
            jyJumpFrom.y = knightForkHome.y;
            carryVel = Vector3.zero;   // (straight up: nothing of the run or a throw goes with it)
            KnightLog("knight_fork", null, "air=1 across=" + F1(across) + " high=" + F1(high),
                      $"포크 밟기 (공중에서) 바닥까지 옆 {across:0.0}m · 높이 {high:+0.0;-0.0}m");
        }

        /// <summary>The rise's speed: from the air, to no higher over its floor than a cast from that floor would go.</summary>
        float KnightForkRise(PawnRushSkillParams s, float up)
        {
            if (!knightForkAir || s == null) return up;
            float over = bodies[0].position.y - standHeight - knightForkHome.y;
            float high = Mathf.Max(0.3f, s.jyJumpHigh - over);
            return Mathf.Sqrt(2f * Gravity4 * high) * (s.leapLift > 0f ? s.leapLift : 1f);
        }

        /// <summary>The dive: the print on the floor it goes home to.</summary>
        void KnightForkDive()
        {
            if (!knightForkSet || !PawnRushKnightFun.ForkHomeOn || NetworkPuppet) return;
            Vector3 home = knightForkHome;
            if (SolidRay(home + Vector3.up, Vector3.down, 3f, out var floor)) home = floor.point;
            CancelReturn4();
            ret4Home = home;
            ret4Face = FlatDir(facing);
            ret4Stage = Ret4Marked;
            ret4Kind = KnightReturnKind;
            Fx(SkillFxKind.S4Return, null, ret4Home, ret4Face, KnightReturnKind * 10, 0f);
        }

        /// <summary>After the stomp: a beat on its back (HomeBeat, so the stomp's "뿌직!" is read before the flight's
        /// "띠용—" takes the word's place), then the flight home over ReturnSeconds. False with no print (as before).</summary>
        bool KnightForkHomeNow()
        {
            if (!PawnRushKnightFun.ForkHomeOn || ret4Stage != Ret4Marked || ret4Kind != KnightReturnKind || NetworkPuppet) return false;
            // (Under JyLand's quarter second: the skill's own end would send it home by the band instead.)
            float beat = Mathf.Clamp(PawnRushKnightFun.HomeBeat, 0f, 0.24f);
            if (beat > 0f)
            {
                knightHomePending = true;
                knightHomeAt = Time.time + beat;
                return true;
            }
            return KnightFlyHome();
        }

        /// <summary>The beat over (KnightForkTick): off home, if the print is still there (a knock or a reset may have
        /// taken it: the band's way, or nothing).</summary>
        void KnightStepPendingHome()
        {
            if (!knightHomePending || Time.time < knightHomeAt) return;
            knightHomePending = false;
            if (ret4Stage == Ret4Marked && ret4Kind == KnightReturnKind) KnightFlyHome();
        }

        bool KnightFlyHome()
        {
            FlyHomeNow4(PawnRushKnightFun.ReturnSeconds);
            if (ret4Stage != Ret4Fly) return false;
            knightHomeWatch = true;
            knightHomeLast = bodies[0].position;
            knightHomeGoal = ret4Home + Vector3.up * standHeight;
            float dist = Flat(ret4Home - FeetPoint).magnitude;
            KnightLog("knight_home", null, "stage=fly dist=" + F1(dist) + " s=" + F1(PawnRushKnightFun.ReturnSeconds),
                      $"포크 밟기 돌아감 {dist:0.0}m ({PawnRushKnightFun.ReturnSeconds:0.##}초)");
            return true;
        }

        /// <summary>The flight home's end: down on the print, or snapped onto it (a wall on the way: a jump of more than a
        /// metre in one step).</summary>
        void KnightWatchHome()
        {
            if (!knightHomeWatch) return;
            Vector3 now = bodies[0].position;
            if (ret4Stage == Ret4Fly && ret4Kind == KnightReturnKind)
            {
                knightHomeLast = now;
                return;
            }
            knightHomeWatch = false;
            bool snapped = (now - knightHomeLast).magnitude > 1f;
            float off = (now - knightHomeGoal).magnitude;
            KnightLog("knight_home", null, "stage=end snap=" + (snapped ? "1" : "0") + " off=" + F1(off),
                      $"포크 밟기 집 도착{(snapped ? " (벽에 막혀 순간이동)" : "")}, 자리와 {off:0.0}m");
        }

        /// <summary>The fork (in place of the shackles): the two nearest other enemies near the flattened <paramref name="e"/>
        /// flung head to head and 헤롱헤롱; one alone knocks its head on the flattened one's. Then home (or the old bounce).
        /// False when off: the shackles as before.</summary>
        bool KnightForkBonk(PawnRushSkillParams s, RagdollPawn e, Vector3 ground, Vector3 dir)
        {
            if (!PawnRushKnightFun.ForkBonkOn || NetworkPuppet) return false;
            RagdollPawn a = null, b = null;
            float da = float.MaxValue, db = float.MaxValue;
            foreach (var o in All)
            {
                if (o == e || !UltFoe(o) || o.SkillUntargetable || o.Floating) continue;   // (12-05 check: as JyStomp's own pick)
                float d = Flat(o.bodies[0].position - ground).magnitude;
                if (d > s.jyForkRange || Mathf.Abs(o.FeetPoint.y - ground.y) > 1.5f) continue;
                if (d < da) { b = a; db = da; a = o; da = d; }
                else if (d < db) { b = o; db = d; }
            }
            float pull = PawnRushKnightFun.BonkPull, dizzy = PawnRushKnightFun.BonkDizzy;
            KnightLog("knight_fork", e, "stage=stomp", $"포크 밟기 → {e.DisplayName} 납작");
            if (a != null)
            {
                // Two (or one and the flattened one): heads flung together, "딱!".
                var other = b != null ? b : e;
                Vector3 ha = a.bodies[(int)BodyId.Head].position, hb = other.bodies[(int)BodyId.Head].position, mid = (ha + hb) * 0.5f;
                a.AddVelocity(FlatDir(hb - ha) * pull + Vector3.up * 1f);
                a.GiveCc(Cc4.Dizzy, dizzy, this);
                if (b != null)
                {
                    b.AddVelocity(FlatDir(ha - hb) * pull + Vector3.up * 1f);
                    b.GiveCc(Cc4.Dizzy, dizzy, this);
                }
                Fx(SkillFxKind.S4Bonk, a, mid, Vector3.up, 2, 0f, hb);
                SkillDetail = Loc.F("{0} 납작!", e.DisplayName) + "  " + (b != null ? Loc.F("{0}, {1} 박치기!", a.DisplayName, b.DisplayName) : Loc.F("{0} 박치기!", a.DisplayName));
                KnightLog("knight_bonk", a, "pair=" + (b != null ? "2" : "1") + " dizzy=" + F1(dizzy),
                          $"박치기 {a.DisplayName}{(b != null ? " · " + b.DisplayName : " (혼자: 납작한 머리에)")} 헤롱 {dizzy:0.#}초");
                if (b != null) KnightLog("knight_bonk", b, "pair=2 dizzy=" + F1(dizzy), null);
            }
            else SkillDetail = Loc.F("{0} 납작!", e.DisplayName);
            if (KnightForkHomeNow()) return true;
            // No way home (its knob off): off its back a metre up, as before.
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Launch(side * 1.6f + dir * 0.6f + Vector3.up * Mathf.Sqrt(2f * Gravity4 * Mathf.Max(0.1f, s.jyStompBounce)));
            return true;
        }

        /// <summary>143 starting off the floor (the passive): no hip bob, which would lift the body.</summary>
        bool KnightKickAir()
        {
            bool air = PawnRushKnightFun.AirSkillsOn && piece == PieceKind.Knight && !OnFloor
                       && PawnRushSkillIds.BaseOf(SlotSkill(cdSlot)) == PawnRushSkillIds.BackKick4;
            knightKickCastAir = air;
            if (air) KnightLog("knight_air_kick", null, "stage=start", "뒷발차기 (공중에서)");
            return air;
        }

        /// <summary>This 143 was started off the floor (KnightKickAir, at its cast).</summary>
        bool knightKickCastAir;

        /// <summary>143 kicking off the floor: no spring (no hop, no bounce ahead). On the floor its hop stays.</summary>
        bool KnightKickAirNoSpring()
        {
            if (activeSkill != PawnRushSkillIds.BackKick4 || OnFloor) return false;
            // 12-05 review (level): one cast in the air by the passive never springs, whatever AirKickNoSpring says - a spring
            // there is a second jump (JY 11-26: no skill carries a body far). That knob is the other case's alone: a kick
            // from the floor that finds none under it at the kick.
            bool castAir = knightKickCastAir && PawnRushKnightFun.AirSkillsOn;
            if (!castAir && !PawnRushKnightFun.AirKickNoSpringOn) return false;
            // (12-05 check: a floor just under it - the wind-up's bob only lifted the hips - keeps the ground hop; started in
            // the air, or off an edge with no floor under it, no spring.)
            if (groundFound && !castAir) return false;
            KnightLog("knight_air_kick", null, "stage=kick spring=0", "뒷발차기 공중 - 반동 없음");
            return true;
        }

        /// <summary>143's wind-up in seconds for the snort on every screen (S3Kick 0's size), or 0: no snort.</summary>
        float KnightSnortSeconds(PawnRushSkillParams s)
        {
            if (!PawnRushKnightFun.SnortOn || s == null || PawnRushSkillIds.BaseOf(SlotSkill(cdSlot)) != PawnRushSkillIds.BackKick4) return 0f;
            float seconds = Mathf.Clamp(s.kickWindup, 0.1f, 2f);
            KnightLog("knight_snort", null, "s=" + F1(seconds), null);
            return seconds;
        }

        /// <summary>A moment of the knight's fun test: the skill log's words (when given) and the play log's line.</summary>
        void KnightLog(string ev, RagdollPawn target, string kv, string words)
        {
            if (words != null) Log($"{DisplayName}: {words}");
            PawnRushKnightFun.Raise(ev, gameObject, target != null ? target.gameObject : null, kv);
        }

        static string F1(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
