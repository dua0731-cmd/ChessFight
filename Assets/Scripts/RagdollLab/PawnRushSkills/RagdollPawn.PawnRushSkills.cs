using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    public enum SkillStage : byte
    {
        None = 0,
        Windup = 1,     // the warning the others see (the bishop: aiming while the key is held)
        Active = 2,     // the move itself: a step, the charge, the leap, the thread in flight
        Link = 3,       // the pawn only: between its two steps
        Recovery = 4,   // stuck for a moment after it
    }

    /// <summary>A moment a skill lands, for the test bed's hit effects (PawnRushSkillFx).</summary>
    public enum SkillFxKind : byte
    {
        QueenBlast, QueenHit,
        RookHit, RookStop, RookWall, RookBarricade,
        BishopWire, BishopTrip,
        KnightStomp, KnightLand,
        KnightTurn, KnightHome,
        KnightLeap, RookSlam,
        PawnStep, PawnHit, PawnHelp,
        // R146: the king's call, by the king on the one called (count: its place; size: the seconds it has, or takes).
        KingCall, KingCallGo, KingCallLand, KingCallEnd,
        // R153: the rook's chain (thrown; on a piece: count 0 an enemy hooked, 1 a teammate offered the handle, 2 a teammate
        // that grabbed it; the pull's end: count 1 a teammate; broken), and a skill key pressed with nothing to aim at (the
        // pawn's second step, the knight's leap: count = the piece).
        RookThrow, RookHook, RookPullEnd, RookChainBreak, SkillFail,
        // 10-26: the bishop's X rope (RagdollPawn.BishopLasso.cs): thrown; round a piece's waist (size: its length); let go
        // (count 1: a taut rope threw the piece; size: how far it was stretched); snapped; come back empty.
        BishopRopeThrow, BishopRopeHook, BishopRopeRelease, BishopRopeSnap, BishopRopeMiss,
        // R652: Pawn Rush movement moments, sent on the host's timed effect stream like the skills' so every PC hears
        // them where it sees them (RagdollPawn.CourseSounds.cs): the dive; a hand taking hold (a pawn, a thing, a wall,
        // a rope); a jump off the floor (count 1: a vault off a ledge); a landing (count 0 on the feet, 1 a flop on
        // the body; size: how fast it came down, m/s). A PC that does not know a kind skips it.
        CourseDive, CourseGrab, CourseJump, CourseLand,
        // 2026-11-17 (승규 "온라인 참가자 pc 에서도 다 들리게 해"): a course obstacle knocked this pawn away (by: the pawn; count:
        // the course's kind of hit; size: how hard, 0..1), raised where the knock-back is given and sent on like the
        // movement moments so every PC hears it (Gameplay.CourseHitSound, CourseHitRelay). Last, so no kind's number moves.
        CourseHit,
        // JY-skill-lab 11-20: the hand feel's moment (RagdollPawn.HandFeel.cs; count: 0 a key started a use, 1 a hit, 2 a
        // miss; size: a hit's hit stop in seconds). After CourseHit, so no kind's number moves; an older PC skips it.
        SkillFeel,
        // JY-skill-lab, the kits' second version (RagdollPawn.KitTwo.cs): a word over a piece's head (target; count: a value
        // to show as "+N" under 100, or one of the words, RagdollPawn.Pop*); a rook's wall risen (at: one end on the floor,
        // normal: the other, dir: its face's way, size: the seconds it stands, count: its number) and broken (count).
        KitPop, KitWall, KitWallBreak,
        // ...and a map crown taken for the ultimate gauge (by: who; at: where; count: the crown's number; size: the seconds
        // until it comes back: RagdollPawn.UltGauge.cs, PawnRushGaugeCrown).
        KitCrown,
        // ...and the 7th rank's wall risen (as KitWall, the rank's height; it moves with the rook's state:
        // RagdollPawn.KitTwoUlts.cs).
        KitRankWall,
        // ...and the team ultimate's 7th rank across the way (as KitWall, its height; target: the first runner it stands
        // before: RagdollPawn.TeamUlts.cs).
        KitTeamWall,
        // ...and the ultimates' shared cast (11-21; RagdollPawn.KnightUlts.cs, PawnRushSkillFx.Ult.cs): the key (by; at: its feet;
        // dir: the camera's way; count: the skill; size: the cast's seconds), an enemy named (target; count: its place in line),
        // the call (target: what it goes at; at: where it goes; count: the skill; size 1: the tour's last leap), an enemy struck
        // (target; count: its place), the landing (at; count: the pieces struck; size: the round, m) and the end (count 1: cut
        // short). Last, so no kind's number moves.
        UltCast, UltMark, UltGo, UltStrike, UltHit, UltEnd,
        // ...and a press timed in an ultimate (11-22; count 1: on the beat, 0: off it; target: the head it goes to, if any).
        UltTiming,
        // The six driven ultimates' own moments (11-22, RagdollPawn.DriveUlts.cs; each read by the ultimate under way): a
        // landing or an impact (at; count: the pieces it hit; size: a level or a radius), a line (at to normal: a beam's
        // stretch, a dash; count: its part; size: its width), a warning on the floor (at; size: its radius; count: its
        // kind) and a change of the body (count: the new state; size: a scale).
        DriveLand, DriveLine, DriveWarn, DriveState,
        // The support slot (11-22, RagdollPawn.Support.cs; by: the leader, target: the one called): the call (at: where what
        // comes starts - the leader's feet, the rope's top, the bridge's or the chain's far end; normal: where it ends; dir:
        // toward the leader; count: the leader's piece; size: the answer's seconds), the answer (count 1 the one called, 0 a
        // rider along the bridge; size: the section used - a count goes over the wire as a byte), a step on the way (count
        // 1 the horse's leap, 2 the drone set down, or
        // a chain's pawn: count its place, size 1 thrown over, -1 toppled), cut on the way, called off, and arrived (count:
        // the leader's rescues; size: the gauge it gave). Last, so no kind's number moves.
        SupCall, SupGo, SupStep, SupCut, SupCancel, SupSaved,
        // The set 3판 (11-23, RagdollPawn.SetThree.cs; drawn by PawnRushSkillFx.SetThree.cs). A count is a byte on the wire
        // (0..255): anything signed rides in size.
        //   S3Bolas      the pawn's throw (at: from, dir: the way, size: speed)
        //   S3BolasCatch caught (target; at: where)        S3BolasEnd  it is over (at; count 0 dropped, 1 let go, 2 the
        //                                                   chop, 3 the two bumped)
        //   S3Stun       stunned (target; size: seconds)   S3HopDive   the knight's dive (target, or none: straight down)
        //   S3Roll       the rook topples to roll (at, dir) S3RollEnd  it stands (count 0 at the end, 1 the slam, 2 a wall)
        //   S3Crack      the ground splitting (at: from, dir, size: speed; count 1 its end, at: there)
        //   S3Tower      a tower round target (at: its feet, size: seconds)   S3TowerFall  it crumbles (target, at)
        //   S3Star       the queen's star (at: her feet, dir: blade 0, size: radius)
        //   S3StarBlade  a blade lit (target; dir: the blade's way; count: the blade, 255 none hit)
        //   S3Check      a check (target; count: which, 1..3)
        //   S3SwordRise  a holy sword beside target (at; dir: where it points; count: the sword's number; size: the fuse)
        //   S3SwordFly   it flies (at: from, normal: to, dir, size: speed)    S3SwordEnd  it is gone (count; target: hit)
        //   S3Bound      bound by light (target; size: seconds)
        //   S3StoneShot  the bishop's stone (at: from, dir: its way, count: its number, size: speed)
        //   S3StoneBreak it breaks (at; count)
        //   S3WaterThrow the holy water's bottle (at: from, normal: where it breaks, size: the flight's seconds)
        //   S3Puddle     the puddle (at; count: the team + 1; size: radius)    S3Slip  a slip in it (target, at, dir)
        // Last, so no kind's number moves.
        S3Bolas, S3BolasCatch, S3BolasEnd, S3Stun, S3HopDive, S3Roll, S3RollEnd, S3Crack, S3Tower, S3TowerFall, S3Star,
        S3StarBlade, S3Check, S3SwordRise, S3SwordFly, S3SwordEnd, S3Bound, S3StoneShot, S3StoneBreak, S3WaterThrow, S3Puddle,
        S3Slip,
        // 11-24 (KITS 6.13): the knight's back kick, remade as the set 3판's basic (RagdollPawn.BookSkills.cs).
        //   S3Kick       at: its feet, dir: the way it faces (the kick goes the other way); count 0 the bob, else 1 + how
        //                many it hit
        S3Kick,
        // 11-24 (the comic effects): a 3판 skill's hit (target; at: its belly, dir: the push, count: which hit) - the roll's,
        // its slam's, the star's, a check's and the stone's (they borrowed the old queen's hit before).
        S3Hit,
        // 11-26, the set 4판 (RagdollPawn.SetFour.cs, RagdollPawn.Cc.cs; drawn by PawnRushSkillFx.SetFour.cs):
        //   S4Cc      a hindrance on target (at: its head; count: Cc4, 0 when it ends; size: seconds)
        //   S4Hop     a tied piece's hop (by; at: its feet, dir: the way)
        //   S4Say     a speech bubble over target (at: its head; count: the words, RagdollPawn.Words4)
        //   S4Trip    the pawn's feet out to both sides (at: feet, dir: its facing, size: seconds); count 1: target tripped
        //   S4Brick   a brick (at: where it hangs; count 0 it appears (size: seconds till it drops), 1 it hit target, 2 the floor)
        //   S4Pit     a pit (at; count 0 dug (size: seconds), 1 target fell in (size: seconds), 2 it closed)
        //   S4Leap    the knight's fork leap (at: from, normal: where it lands, size: the flight's seconds)
        //   S4Bonk    heads knocked (at: the middle; target: one; normal: the other's head; count 1 one stomped, 2 two)
        //   S4Sermon  the little bishop onto target's shoulder (at: from, size: seconds)
        //   S4Charge  the rook's charge (at: feet, dir: the way; count 0 the bow, 1 the run, 2 a wall (at: there), 3 the end)
        //   S4Cap     a wall stone onto target's head (size: seconds)
        //   S4Crown   the queen's crown (count 0 thrown: at from, normal to, size the flight; 1 it sits on target (size: seconds),
        //             2 it missed: at)
        //   S4Shout   the queen's shout (at: chest, dir: facing; count 0 the breath (size: seconds), 1 the shout (size: range))
        //   S4Puddle  the set 4 holy water's puddle (at; size: radius; count: team + 1; the bottle flies as S3WaterThrow)
        S4Cc, S4Hop, S4Say, S4Trip, S4Brick, S4Pit, S4Leap, S4Bonk, S4Sermon, S4Charge, S4Cap, S4Crown, S4Shout, S4Puddle,
        // The set 4판's bundle 나 (RagdollPawn.SetFourB.cs; PawnRushSkillFx.SetFourB.cs):
        //   S4Poison  the poisoned pawn: 0 set down (at; size: seconds), 1 taken (target), 2 gone (at)
        //   S4Storm   the clockwork pawns: 0 out (at: the middle one's start, dir; size: speed; normal: range, time, gap),
        //             10 + i caught one (target, at), 20 + i stopped or fell off (at), 30 + i knocked over (target, at)
        //   S4Slam    the knight's seat: 0 off (target: the enemy it hops onto, if one; at, normal: where; size: flight), 1 down
        //   S4Neigh   round the back: 0 off (target; size: time), 1 the neigh (target)
        //   S4Cloud   the rain cloud over the target (size: delay + rain)
        //   S4Censer  0 the censer swinging (size: seconds), 1 one caught in the smoke (target)
        //   S4Bell    0 over the head (target, at; size: delay), 1 rung on a head (target; size: seconds), 2 on the floor (at)
        //   S4Crook   0 the staff out (at: root, dir; size: time; normal: its full reach), 1 hooked (target; size: flight;
        //             normal: where it comes down), 2 missed (at: the tip)
        //   S4Wall    the rampart (count: the wall's number; at, normal: its ends; size: seconds)
        //   S4Slide   0 off sideways (dir; size: time), 1 done
        //   S4Mower   0 the blade on (size: seconds), 1 one mown (target), 2 off
        //   S4Fan     the queen's fan: 0 a dash (target; size: time), 1 the smack (target), 2 ducked (target), 3 a check
        //             (target; count's hit in its size), 4 the chase on (target; size: seconds), 5 the chase over
        //   S4Sac     0 the glow (size: time), 1 the bang (size: range), 2 put together again
        S4Poison, S4Storm, S4Slam, S4Neigh, S4Cloud, S4Censer, S4Bell, S4Crook, S4Wall, S4Slide, S4Mower, S4Fan, S4Sac,
        // The set 4판's bundle 다 (RagdollPawn.SetFourC.cs; PawnRushSkillFx.SetFourC.cs):
        //   S4Promo   0 the countdown on (size: seconds), 1 promoted (size: gold seconds), 2 fizzled
        //   S4Burrow  0 under the floor (size: seconds at most), 1 up again (count's n in the size: none when cut short)
        //   S4Pin     0 thrown (at, dir; size: speed; normal: its farthest), 1 pinned (target; at: the spot; size: seconds),
        //             2 missed (at)
        //   S4Dive    0 the mark (at; size: crouch + flight), 1 off (at: from; normal: the mark; size: flight), 2 down
        //             head first (size: stuck seconds), 3 out again
        //   S4Timber  0 growing (at: its feet, dir; size: time), 1 falling (size: time), 2 down, a bridge (size: seconds;
        //             normal: its far end), 3 up again
        //   S4Pig     0 the gate open (size: seconds), 1 swallowed (target), 2 spat (target, at), 3 the gate shut
        //   S4Lift    the tower rising under it (at: its foot; size: seconds standing)
        //   S4Carpet  0 rolling out (at, dir; size: speed; normal: length, width, seconds), 1 one rolled up (target; size)
        //   S4Throne  0 the shadow and the leap (at: the shadow; normal: from; size: flight), 1 down on it (size: sitting)
        //   S4Gambit  0 the pieces hung (at: the middle, dir; size: delay; normal: radius, every, height), 1 + i one down (at)
        S4Promo, S4Burrow, S4Pin, S4Dive, S4Timber, S4Pig, S4Lift, S4Carpet, S4Throne, S4Gambit,
        // The user's own ten (JY, USER_SKILLS 5장; RagdollPawn.SetFourJY*.cs, PawnRushSkillFx.SetFourJY*.cs):
        //   S4Flat     a flattened piece's jump press (target: it; count: presses so far, size: presses needed)
        //   JyStep     0 crouch and two steps (at feet, dir; size: step time), 1 the diagonal cells lit (count: 1 left,
        //              2 right, 3 both taken by an enemy; size: window), 2 the headbutt (target; at: contact), 3 window over
        //   JyRope     0 rope out, 1 put away, 2 spinning (size: seconds to full), 3 thrown (at: hand, dir; size: flight
        //              seconds; normal: where it comes down), 4 caught (target), 5 the neck chop (target), 6 missed (at)
        //   JyStomp    0 crouch, 1 up (size: rise seconds), 2 a mark (target; count: 1 the one to stomp, 2 any other),
        //              3 dive (target), 4 stomped (target), 5 the fork ring (at; size: radius), 6 a fork shackle (target),
        //              7 landed (at)
        //   JySword    0 the sword in the hand (size: summon seconds), 1 thrown (at: hand, dir: its first way; size: speed),
        //              2 the cross down (target: the one bound; at: its foot; dir: the throw's way; size: seconds), 3 a miss
        //              stuck in the floor (at)
        //   JyBow      0 the aim (target: the leader; size: seconds), 1 fired (target; at: the muzzle; size: speed), 2 taken
        //              by another (target: it), 3 the leader hit (target; dir: back along the course), 4 the smoke blown off
        //   JyBeam     0 the aim (size: seconds), 1 fired (at, dir; size: length), 2 + i the i-th on it frozen (target)
        //   JyGiant    0 the breath (at: where it grew; size: seconds), 1 grown (size: seconds), 2 a kick (target), 3 back
        //              to where it grew (at: there; normal: where it was)
        //   JyStrong   0 the flex (size: seconds), 1 strong (size: seconds), 2 lifted (target; size: its seconds to slip
        //              out), 3 thrown (target; dir), 4 slipped out (target), 5 over
        //   JyTWall    0 the stamp (at: feet, dir; size: seconds), 1 the split (at: there, dir: the stem's)
        //   JyBuild    0 the clone out (at, dir; size: the wall to build), 1 a turn (at, dir: the new way; count: turns),
        //              2 shut in (target), 3 done (at: the clone), 4 cut short (at)
        //   JyWallLeg  a wall leg growing (count: the wall's id; at: its start, dir; size: m/s; normal: its most, height,
        //              thickness): another PC stands its picture and grows it
        //   JyWallEnd  a wall leg done growing (count: the id; at: its end; size: seconds it stands from now)
        S4Flat, JyStep, JyRope, JyStomp, JySword, JyBow, JyBeam, JyGiant, JyStrong, JyTWall, JyBuild, JyWallLeg, JyWallEnd,
        // USER_SKILLS 9장 (the round-1 skills under the movement rule; RagdollPawn.SetFourFix.cs, PawnRushSkillFx.SetFourFix.cs):
        //   S4Return   the way back: count = stage + 10 * skill (1 땅속 헤엄, 2 더 루우욱!, 3 착석!); stage 0 the print (at),
        //              1 the band (at: the body, normal: the print; size: seconds), 2 the flight (size: seconds), 3 home
        //              (at: the print), 4 the print gone (a reset)
        //   S4Teeter   stopped at an edge (at: the toe, dir: the way; size: seconds)
        S4Return, S4Teeter,
        // R967: an emote started (RagdollPawn.Emote.cs; played by GameEmotes on every screen): by the pawn; at: the floor
        // under it; dir: its facing; count: EmoteSlots.Pack(piece, emote). Last, so no kind's number moves; an older PC
        // skips it.
        Emote,
        // 12-05, the tease loop 1 (놀림 고리; PawnRushTease, PawnRushBlame): raised by the PC that simulates the pieces, sent on
        // like the skills' moments. count: the moment in bits 0-2 - 0 a blame (by: the enemy blamed; target: the piece that
        // fell over or fell; at: its hips), 1 a revenge (by: the avenger; target: the one paid back; at: the avenger's hips),
        // 2-7 free for the tease and its reply - then a blame's how in bits 3-5 (PawnRushTease.BlameHow) and what in bits
        // 6-7 (PawnRushTease.BlameWhat). Last, so no kind's number moves; an older PC skips it.
        // Part B (RagdollPawn.Tease.cs, PawnRushTeaseShow): 2 a tease on the piece just blamed (target: it), 3 a reply to
        // the blamer (target: it), 4 any other picture over the head (target: none, or a chained reply's blamer); by: the
        // teaser; at: its head; then the mood in bits 3-5 (EmoteSlots), half size in bit 6, "갚았다!" in bit 7
        // (PawnRushTease.Pack). 5-7 are still free.
        Tease,
        // R1020: a wall climb started (count 1) or ended (count 0) - by the pawn; at: its hips (RagdollPawn.CourseSounds.cs,
        // where the body is simulated; the host's stream sends it on). PawnRushClimbSfx holds the climbing taps loop in
        // between. Last, so no kind's number moves; an older PC skips it.
        CourseClimb,
        // R1034 (skill priority D6): a respawn's guard from the skills began - by and target: the piece; at: its hips; dir:
        // its facing; size: the seconds (RagdollPawn.RespawnGuard.cs). Every PC counts them itself and its enemies' screens
        // blink the body meanwhile (PawnRushSkillFx.RespawnBlink.cs). Last, so no kind's number moves; an older PC skips it.
        RespawnGuard,
        // R1253: the knight's leap (220) and rage (221), all their moments - by: the knight; target: the one struck, tied or
        // paid by; at: where; dir: its way; count: which moment (RagdollPawn.Kr*); size: seconds or metres; normal: a second
        // place (the landing, the mark) or number (RagdollPawn.KnightRush.cs, PawnRushSkillFx.KnightRush.cs).
        KnightRush,
        // R1252: the queen's greatsword, 연속 체크 (RagdollPawn.QueenBlade.cs). count: what happened (QueenBladeFx), target: the one
        // struck, at / dir: where and which way, size: its seconds or how hard, normal.x: the "체크!"s of the combo so far.
        QueenBlade,
        // R1251: the bishop's prayer and its 24 results - count: the moment (RagdollPawn.PrayStart ..), size: the step or the
        // result, by: the bishop, target: the one it happens to, normal: x the result's own small number, y its thing's
        // (RagdollPawn.Prayer.cs, PawnRushSkillFx.Prayer.cs). Last, so no kind's number moves; an older PC skips it.
        Prayer,
        // R1250, the bishop's rope as a real one (RagdollPawn.BishopCord.cs, SkillRope.cs). RopeSwing: the loop starts round over
        // its head (size: the seconds of the first turn). RopeAnchor: hooked on the floor (count 0) or a wall (1); at: there,
        // dir: its normal. RopeSlam: the enemy on it is swung up, to the left (0) or the right (1), size the seconds; crashes on
        // the floor (2) or against a wall (3). RopeYank: hauled in - the lean (0), off his feet toward the bishop (1) or the
        // corner the rope goes round (2); flung into it (3, by and target: him). RopeTie: the bishop goes down to tie (0); tied to
        // a peg (1), a wall (2), another enemy (3), size: how long it stays. RopeTrip: someone fell over it, by the legs (0) or
        // the neck (1). RopeWound: wound round his legs, he falls. RopeLoose: a tied rope comes loose. Last, as ever.
        RopeSwing, RopeAnchor, RopeSlam, RopeYank, RopeTie, RopeTrip, RopeWound, RopeLoose,
        // R1259 (폰 러쉬 추가판, RagdollPawn.Giant.cs): the pawn on the 7th rank (by; count 1 on, 0 off) and the giant pawn (by; count 0: it
        // begins - size: how many times its size, normal.x: its seconds, normal.y: the piece it was - else a step, a leap, a slam, one it
        // hits (target), a part of the hall it breaks (at: that part's foot): RagdollPawn.Giant*). Every PC counts its seconds itself.
        SeventhRank, GiantPawn,
    }

    public struct SkillFxEvent
    {
        public SkillFxKind kind;
        public RagdollPawn by, target;
        /// <summary>Where it happened: the ground under a blast or a landing, the contact of a hit.</summary>
        public Vector3 at, dir;
        /// <summary>The face it happened on, pointing out of it: the wall or barricade a charge met (zero if none).</summary>
        public Vector3 normal;
        /// <summary>The rook's hit number, the queen's pieces hit, a trip's number.</summary>
        public int count;
        /// <summary>A radius or a length (the queen's ring, the bishop's line).</summary>
        public float size;
        /// <summary>The thing the effect lasts as long as (the bishop's wire).</summary>
        public UnityEngine.Object source;
        /// <summary>R1134: on a PC told of something that stands only after it was put there (<see cref="Told"/>), s ago it
        /// happened. 0 for every other: now.</summary>
        public float late;

        /// <summary>R1134: told over a second after: it stood already, so it is drawn without the sound, shake and splash of its
        /// beginning (or not at all, one that only ends or marks something).</summary>
        public bool Old { get { return late > (float)(SkillEventAge.StaleMs / 1000d); } }

        /// <summary>R1134: this PC only draws what the moment stands on the course, the host's is the solid one: the piece is
        /// another PC's, or its player has left since (the host raises its own with the piece at hand). Without the second, who
        /// came in after the builder had gone met a wall it did not see.</summary>
        public bool DrawnOnly { get { return by == null || by.NetworkPuppet; } }

        /// <summary>R1134: how long the host tells of the moment (ms; 0: as long as of any, SkillWire.EventLifeMs). What it
        /// puts on the course for a while - the rook's walls and towers, the holy water's puddles - stops or traps a piece on
        /// the host alone, and every other PC draws it from the moment alone: one that was cut off for over a second as a wall
        /// went up, or came in while it stood, saw the pieces stopped by nothing (up to 7 s; the wall of the user's rook,
        /// PawnRushSkillIds.WallBuild, is in the game's own loadout). Longer than any of them stands, and an end as long as a
        /// beginning, so nobody is told only of the beginning.</summary>
        public static uint KeepMs(SkillFxKind kind)
        {
            switch (kind)
            {
                case SkillFxKind.JyWallLeg:
                case SkillFxKind.JyWallEnd:
                case SkillFxKind.S4Wall:
                case SkillFxKind.S4Lift:
                case SkillFxKind.S4Puddle:
                case SkillFxKind.S3Puddle:
                case SkillFxKind.S3Tower:
                case SkillFxKind.S3TowerFall:
                case SkillFxKind.KitWall:
                case SkillFxKind.KitRankWall:
                case SkillFxKind.KitTeamWall:
                case SkillFxKind.KitWallBreak:
                // (Traps, not in the game's own loadout: the pit waits 6 s, the poisoned pawn 8, the censer's smoke 4 and 3.)
                case SkillFxKind.S4Pit:
                case SkillFxKind.S4Poison:
                case SkillFxKind.S4Censer:
                    return 15000;
                case SkillFxKind.SeventhRank:   // (R1259: whoever comes in late sees it too)
                    return 15000;
                default:
                    return 0;
            }
        }

        /// <summary>R1259: <see cref="KeepMs"/> of this moment: of a giant only that it became one and what it broke are told for long (its
        /// steps and blows are over at once).</summary>
        public uint Keep { get { return kind != SkillFxKind.GiantPawn ? KeepMs(kind) : count == RagdollPawn.GiantBegins || count == RagdollPawn.GiantBreaks ? 20000u : 0u; } }

        /// <summary>R1134: a PC is told of the moment <paramref name="ms"/> after the poses it goes with (SkillEventAge). One of
        /// those above is then drawn for the time it has left. False: it is not to be shown any more.</summary>
        public bool Told(double ms)
        {
            uint keep = Keep;
            if (SkillEventAge.Gone(keep, ms)) return false;
            if (!SkillEventAge.CatchesUp(keep, ms)) return true;
            late = (float)(ms / 1000d);
            switch (kind)
            {
                case SkillFxKind.S4Wall:
                case SkillFxKind.S3Tower:
                case SkillFxKind.KitWall:
                case SkillFxKind.KitRankWall:
                case SkillFxKind.KitTeamWall:
                    size -= late;   // (the seconds it stands)
                    return size > 0.3f;
                case SkillFxKind.S4Pit:
                case SkillFxKind.S4Poison:
                    if (count != 0) return true;   // (sprung or gone: it ends the picture of it)
                    size -= late;                  // (laid: the seconds it waits)
                    return size > 0.3f;
                case SkillFxKind.GiantPawn:
                    return count != RagdollPawn.GiantBegins || late < normal.x - 1f;
                case SkillFxKind.S4Censer:
                    if (count != 0) return !Old;   // (somebody coughed in it)
                    size -= late;
                    return size > 0.3f;
                default:
                    return true;   // (their effects read "late", or they only end one)
            }
        }
    }

    /// <summary>
    /// The Pawn Rush piece skills (Docs/Skills/DESIGN.md §3-7; R153 the skill plan v0.3, 승규 님 10-16): pawn "first two
    /// steps" (the second homes onto a downed teammate or an enemy), knight "fork leap" (only at an enemy, onto its head),
    /// bishop "guarded X trap" (only while the bishop stays near it), rook "straight chain pull" (RagdollPawn.RookChain.cs),
    /// queen "ring shove". The king (R146 "왕의 부름", RagdollPawn.KingCall.cs) is out of Pawn Rush since R153; its code
    /// stays, and the rook's pull moves a piece its way.
    ///
    /// Off unless something hands the pawn its numbers (<see cref="PawnRushSkills"/>): only the Pawn Rush skill
    /// test scene does, so Queen of the Hill, Sword Fight and the network match run exactly as before. The skill
    /// key is fed in separately (<see cref="SetSkillInput"/>; F in the test scene, R74). The rook and the bishop aim
    /// first: the key starts the aim, the left click (the dive's button) fires, the right click or the key again
    /// calls it off.
    /// The previz numbers stay as they are; a step, a charge or a leap only never makes the piece slower than it
    /// was going (D2). Offline only for now: the network packets do not carry the skill key.
    /// </summary>
    public partial class RagdollPawn
    {
        /// <summary>The skills' numbers; null = this pawn has no Pawn Rush skills (every other scene).</summary>
        public PawnRushSkillParams PawnRushSkills { get; set; }

        /// <summary>Every result a skill produces, for the test bed's log.</summary>
        public static event Action<RagdollPawn, string> SkillLog;

        /// <summary>Every moment a skill lands, for the test bed's hit effects; nothing else listens.</summary>
        public static event Action<SkillFxEvent> SkillFx;

        /// <summary>Raise a skill's moment from outside a pawn: a tripwire's, or (R111) one a network client was sent.</summary>
        public static void RaiseSkillFx(SkillFxEvent e)
        {
            if (e.kind == SkillFxKind.BishopRopeThrow && e.by != null && e.by.NetworkPuppet)
            {
                e.by.HearLassoThrown(e.size);   // (R1227)
                e.by.HearCordThrown(e.size);    // (R1250)
            }
            if (e.kind == SkillFxKind.KnightRush) KrSee(e);
            SkillFx?.Invoke(e);
        }

        void Fx(SkillFxKind kind, RagdollPawn target, Vector3 at, Vector3 dir, int count = 0, float size = 0f, Vector3 normal = default)
        {
            var e = new SkillFxEvent { kind = kind, by = this, target = target, at = at, dir = dir, count = count, size = size, normal = normal };
            if (kind == SkillFxKind.KnightRush) KrSee(e);   // R1253: what every PC's screen goes by (RagdollPawn.KnightRush.cs)
            SkillFx?.Invoke(e);
        }

        Vector3 SkillContact(RagdollPawn other) =>
            Vector3.Lerp(bodies[(int)BodyId.Chest].position, other.bodies[(int)BodyId.Chest].position, 0.5f);

        SkillStage skillStage;
        float stageTime, skillGrace;   // (the cooldown is each slot's: skillCooldownLeft, cooldownTotal in RagdollPawn.SkillPlans.cs)
        bool skillPressed, skillConfirm, skillCancel, skillGrabRaw, skillGrabLatch, aimLocked;
        Vector3 skillMoveRaw;
        // A dash (the pawn's steps): a fixed speed along a fixed line for a while.
        bool dashing;
        Vector3 skillDir = Vector3.forward;
        float dashBase, dashLeft;
        int pawnStep;
        bool pawnBuffered, pawnStepHit, pawnHelped;
        // R153: the one the second step goes for (a downed teammate or a standing enemy in front), found during the first.
        RagdollPawn pawnTarget;
        float pawnFailAt = -10f;
        readonly HashSet<RagdollPawn> skillHitSet = new HashSet<RagdollPawn>();
        readonly Collider[] skillOverlap = new Collider[48];
        // Getting up: skills only stagger for a moment (§2.4); the pawn's help makes it longer (R153: no more haste).
        float getUpGuardLeft, pendingGuard;
        PawnState skillSeenState = PawnState.Active;
        // Knight (R153): the enemy it would leap at (found every step while idle), the one it flies at, where it comes down
        float knightAir, knightFlight, knightAcross;
        bool knightTapped;
        Vector3 knightSpot;
        RagdollPawn knightCandidate, knightTarget;
        // Bishop
        Vector3 bishopPoint, bishopYaw = Vector3.forward, bishopFrom;
        bool bishopValid;
        float bishopFlight;
        // Telegraphs
        LineRenderer markA, markB, markC, markD, markE;
        readonly LineRenderer[] markPegs = new LineRenderer[4];
        MeshRenderer markLanding, markLandingInner;
        float blastFlash;

        public SkillStage SkillStage => skillStage;
        public float SkillStageTime => stageTime;
        public float SkillCooldown => Mathf.Max(0f, skillCooldownLeft);
        public float SkillCooldownTotal => cooldownTotal;
        public float GetUpGuardLeft => Mathf.Max(0f, getUpGuardLeft);
        public bool SkillDashing => dashing;
        public int SkillUses { get; private set; }
        public string SkillDetail { get; private set; } = "";
        public string LastSkillHit { get; internal set; } = "-";

        /// <summary>A rook or a bishop between its key and the left click.</summary>
        public bool SkillAiming => Aiming && planPhase != PlanPhase.Aim;   // (plan 1-나's aim has its own marks: PlanPhaseNow)
        public bool BishopAiming => skillPiece == PieceKind.Bishop && skillStage == SkillStage.Windup;
        public bool BishopAimValid => bishopValid;
        public Vector3 BishopAimPoint => bishopPoint;
        public Vector3 BishopAimYaw => bishopYaw;
        /// <summary>The enemy the knight flies at, or (idle) the one its key would leap at; null: its key does nothing.</summary>
        public RagdollPawn KnightMarked => knightTarget != null ? knightTarget : knightCandidate;
        /// <summary>The knight is in its leap at an enemy (every PC: the host sends the target).</summary>
        public RagdollPawn KnightTarget => knightTarget;
        /// <summary>The one the pawn's second step would go for (null: the second press does nothing).</summary>
        public RagdollPawn PawnTarget => pawnTarget;
        /// <summary>The pawn's step under way (1 or 2; every PC: the host sends it).</summary>
        public int PawnStepNumber => pawnStep;
        /// <summary>On the floor, or just off it (the coyote time).</summary>
        public bool OnTheFloor => OnFloor;
        /// <summary>The knight's landing is to be shown: in its leap, until it has come down on the head.</summary>
        public bool KnightShowsLanding => skillPiece == PieceKind.Knight && skillStage == SkillStage.Active && !knightTapped;
        public Vector3 KnightLandingSpot => knightSpot;
        /// <summary>The bishop's throw: where its X leaves from and how long it flies.</summary>
        public Vector3 BishopThrowFrom => bishopFrom;
        public float BishopThrowTime => bishopFlight;
        /// <summary>Set by the effects when they draw the skills' telegraphs themselves (design A, R90): the plain
        /// lines (SkillMarks) are not drawn then.</summary>
        public static bool SkillMarksHidden { get; set; }

        bool Aiming => (skillStage == SkillStage.Windup && !aimLocked
                        && (skillPiece == PieceKind.Rook || skillPiece == PieceKind.Bishop || skillPiece == PieceKind.King))   // R146: the king's list, its clicks the list's
                       || planPhase == PlanPhase.Aim;   // plan 1-나 (RagdollPawn.SkillPlans.cs): the bishop, the rook and the queen aim

        /// <summary>A skill is moving this pawn into others, or has just stopped doing so: contacts between
        /// pawns are the skill's to judge, not the collision knockdown's.</summary>
        // R1030 ② 다듬기 5 (사용자 "궁극기 중 상대한테 내려 찍을 때 어떨 때 넘어지면서 궁극기가 캔슬이 돼"): the queen in her 여왕
        // 강림 flight too - her body is carried by the flight, so a bump with a piece (diving onto it, or one thrown into her)
        // is no hit; what her dive does to them is the dive's own rule (QdDiveStep). A skill that floors her still cuts it.
        // R1038 (사용자 "상대한테 내려 찍을 때 캔슬이 돼"): the knight in its 나이트메어 the same - carried onto a head in the
        // air and standing on it (NmCarried), then a moment after it comes down (skillGrace, NmLandGrace); RagdollPawn.Nightmare.cs.
        // R1030 (2027-01-01): and the queen through her 체크메이트 일섬 - placed at every step, her cuts go through the pieces.
        bool SkillShielded => dashing || skillGrace > 0f || qdFlying || NmCarried || CmPlaced;

        /// <summary>R1049 (ultNoBump, Sword Fight only: its RushParams alone set it; skill priority §3-1 U4 "궁극기 중에는
        /// 부딪혀서 넘어지지 않는다"): this piece is driving its ultimate (DriveUltRunning: from its key to the end of the moment
        /// after its judgement), so a hard bump with another piece's body does not floor it (OnPartCollision) - the walking
        /// king, the rolling rook and the hovering bishop, and the queen and the knight outside the flights SkillShielded
        /// covers. Its own side only: what the bump does to the other piece is as it was, and so is a fall - a floor or a
        /// wall it hits, no floor under it.</summary>
        bool UltBumpProof => PawnRushSkills != null && PawnRushSkills.ultNoBump && DriveUltRunning;


        public static string SkillName(PieceKind kind) => kind switch
        {
            PieceKind.Pawn => "첫 두 걸음",
            PieceKind.Knight => "꺾어 도약",   // R666: the promotion card's name (was "포크 도약")
            PieceKind.Bishop => "교차 밧줄",   // R666: the promotion card's name (was "지키는 X자 덫")
            PieceKind.Rook => "직선 사슬 견인",
            PieceKind.Queen => "팔방 밀치기",
            PieceKind.King => "왕의 부름",
            _ => "",
        };

        /// <summary>The skill key went down this frame (kept until the next physics step reads it). The aim's
        /// left and right clicks come in with the pawn's own input (the dive and the grab).</summary>
        public void SetSkillInput(bool pressed) => skillPressed |= pressed;

        /// <summary>Drop whatever skill is under way and start the cooldown over (the test bed's piece switch).</summary>
        public void ResetSkill()
        {
            SupportReset();   // (a support it was in ends: RagdollPawn.Support.cs)
            ClearSkills();
            for (int k = 0; k < slotCd.Length; k++) slotCd[k] = slotCdTotal[k] = 0f;
            activeSlot = -1;
            activeSkill = 0;
            cdSlot = 0;
            bindLeft = 0f;
            EndPin();
            ClearFeel();
            ClearPoolStates();
            ClearPrayer();   // R1251 (RagdollPawn.Prayer.cs)
            StartGauges();   // the ultimates' gauges start empty (RagdollPawn.PoolUltimates.cs)
        }

        void Log(string text) => SkillLog?.Invoke(this, text);

        /// <summary>This bishop's wire tripped <paramref name="target"/> (SkillTripwire).</summary>
        public string SkillTrip(RagdollPawn target, Vector3 push) => SkillHit(target, push, true, "교차 밧줄");

        // ---------------------------------------------------------------- tied up (R138)

        // R138 (승규 님 10-14: "비숍이 스킬을 사용 할 때 밧줄에 걸려서 넘어 지는 게 아니라 밧줄에 묶이게 해줘 (실제 밧줄에 묶이는게
        // 잘 보여야 돼)"): a piece the bishop's wire catches is tied up where it stands, not tripped: held on the spot, its
        // arms bound to its sides, its keys doing nothing, until the rope lets go (or a knockdown frees it).
        float bindLeft, bindTotal;
        Vector3 bindAt;

        /// <summary>Tied up by a bishop's rope now (R138; the host's own pieces: a client's puppet does not know).</summary>
        public bool SkillBound => bindLeft > 0f;
        public float SkillBindLeft => Mathf.Max(0f, bindLeft);
        public float SkillBindTotal => bindTotal;

        /// <summary>This bishop's wire ties <paramref name="target"/> up for <paramref name="seconds"/> (R138, SkillTripwire): it
        /// stands where it was caught. A piece already down is not tied; one just up from a fall only staggers.</summary>
        public string SkillBind(RagdollPawn target, float seconds, string cause)
        {
            if (target == null || target.NetworkPuppet) return "-";
            if (target.SkillUntargetable)
            {
                // On its way in to a king (R146), just respawned or on the finish pad (R153): nothing takes.
                target.LastSkillHit = $"{cause}: 스킬 대상 아님";
                return "대상 아님";
            }
            string result;
            if (target.State != PawnState.Active)
                result = "넘어져 있어 안 묶임";
            else if (target.getUpGuardLeft > 0f)
            {
                target.Stagger(PawnRushSkills != null ? PawnRushSkills.guardStagger : 0.3f);
                result = "기상 보호 → 휘청";
            }
            else
            {
                target.BeBound(seconds);
                result = $"묶임 {seconds:0.0}초";
            }
            target.LastSkillHit = $"{cause}: {result}";
            return result;
        }

        /// <summary>The rope that tied it is gone (its wire broken or replaced): free at once (R138).</summary>
        public void SkillUnbind() => bindLeft = 0f;

        void BeBound(float seconds)
        {
            bindLeft = bindTotal = Mathf.Max(0.1f, seconds);
            bindAt = bodies[0].position;
            LetGo(0.3f);
            if (hookPhase == HookPhase.Charging) DropHook();
            if (PawnRushSkills != null && skillStage != SkillStage.None)
            {
                // Tied mid-skill: it ends here, and the cooldown runs as if it had finished.
                Log($"{DisplayName}: {SkillName(skillPiece)} 끊김 (묶임)");
                bool firedAlready = skillPiece == PieceKind.Bishop && skillStage == SkillStage.Active;
                ClearSkills();
                if (!firedAlready) StartCooldown(PieceCooldown(PawnRushSkills));
            }
        }

        /// <summary>Tied up (R138): pulled back to where the rope caught it and held there, standing.</summary>
        void HoldBound(float dt)
        {
            Vector3 own = Flat(bodies[0].linearVelocity) - carryVel;
            Vector3 want = Vector3.ClampMagnitude(Flat(bindAt - bodies[0].position) * 8f, 2f);
            AddVelocity(want - own);
            anchorVel = want + carryVel;
            Vector3 hp = bodies[0].position;
            anchorPos = new Vector3(hp.x + anchorVel.x * dt, anchorPos.y, hp.z + anchorVel.z * dt);
            anchor.MovePosition(anchorPos);
        }

        // ---------------------------------------------------------------- the step hooks

        /// <summary>Before the jump and the run: a skill that roots the piece takes the keys away.</summary>
        void PreSkills()
        {
            if (PawnRushSkills == null) return;
            GiantKeys();             // R1259: a giant's keys are its own (RagdollPawn.Giant.cs)
            RushKeys();              // R1259: the 7th rank's rush, too (RagdollPawn.SeventhRush.cs)
            RecordSkillTrail();      // R819: where this piece is, for the online casters' look-back (RagdollPawn.SkillLag.cs)
            skillMoveRaw = input.move;
            skillGrabRaw = input.grab;
            PreLassoDrag();          // 10-26: a bishop's rope's drag of the last step taken off before the run
            PreCordDrag();           // (R1250: the real rope's)
            HoldKeysForKingCall();   // R146: on its way in to its king
            SupportKeys();           // 11-22: G's press, the leader standing for its support, the one carried (RagdollPawn.Support.cs)
            ChainGrabKey();          // R153: a rook's chain handle held out to it (the right click), or riding the chain
            PlanKeys();              // plan 1-나: in a castling's flight
            CcKeys();                // the set 4판's hindrance on the keys: dizzy, tired, tied, stuck (RagdollPawn.Cc.cs)
            FunBuildWalkAfterCc4();  // 12-05 review: the building rook's walk, turned by a hindrance, looked at for a drop again
            if (Aiming)
            {
                // Aiming: the left click (the dive) fires the skill and the right click (the grab) calls it off.
                skillConfirm |= input.shove;
                skillCancel |= input.grab && !skillGrabLatch;
                input.shove = false;
            }
            if (skillPiece == PieceKind.Bishop && lassoPhase != LassoPhase.None)
            {
                // 10-26: holding its rope, the right click lets go; the left click does nothing; it walks (no sprint).
                if (lassoPhase == LassoPhase.Hold) skillCancel |= input.grab && !skillGrabLatch;
                input.sprint = false;
                input.shove = false;
                input.shoveHeld = false;
                input.grab = false;
            }
            if (skillPiece == PieceKind.Bishop && cordPhase != CordPhase.None) CordKeys();   // R1250: the slams, the swing, the tie (RagdollPawn.BishopCord.cs)
            // A right click that was down when the aim began, or that called it off, grabs nothing until let go.
            if (skillGrabLatch && !input.grab) skillGrabLatch = false;
            if (Aiming || skillGrabLatch) input.grab = false;
            if (bindLeft > 0f)
            {
                // Tied up (R138): the keys still arrive, they just do nothing.
                input.move = Vector3.zero;
                input.jump = false;
                input.sprint = false;
                input.shove = false;
                input.shoveHeld = false;
                input.grab = false;
            }
            // Aiming, the rook walks (and jumps) as usual but cannot sprint; from the click to the end it stays put (R153).
            if (Aiming && skillPiece == PieceKind.Rook) input.sprint = false;
            FunHudKeys();   // 12-05 fun test: the old step's jump cut, the bishop's belly slide, the rook's run (RagdollPawn.FunHud.cs)
            bool rooted = dashing || skillStage == SkillStage.Recovery
                          || (skillStage == SkillStage.Windup && (skillPiece == PieceKind.Queen || (skillPiece == PieceKind.Rook && aimLocked)))
                          || (skillPiece == PieceKind.Rook && skillStage == SkillStage.Active);
            if (!rooted) return;
            input.move = Vector3.zero;
            input.jump = false;
            input.sprint = false;
            input.shove = false;
        }

        /// <summary>After the run: the skills set the body's speed on top of what the run asked for.</summary>
        void UpdateSkills(float dt)
        {
            var s = PawnRushSkills;
            if (s == null) return;
            if (GiantStep(dt)) return;   // R1259: a giant runs no skill
            SeventhStep(dt);
            bool press = skillPressed, confirm = skillConfirm, cancel = skillCancel;
            skillPressed = skillConfirm = skillCancel = false;
            // The loadout (the skill window): the other slots' keys, every slot's cooldown, and the slot whose cooldown the
            // old skills' code reads and writes - the skill's under way.
            for (int k = 1; k < slotKeys.Length; k++)
            {
                slotPress[k] = slotKeys[k];
                slotKeys[k] = false;
            }
            for (int k = 0; k < slotCd.Length; k++) slotCd[k] -= dt;
            cdSlot = SkillRunning && activeSlot >= 0 ? activeSlot : 0;
            getUpGuardLeft -= dt;
            skillGuardLeft -= dt;
            skillGrace -= dt;
            blastFlash -= dt;
            if (bindLeft > 0f)
            {
                // Tied up (R138): held on the spot until the rope lets go; a knockdown (or the water) frees it at once.
                bindLeft -= dt;
                if (State != PawnState.Active || Floating) bindLeft = 0f;
                else HoldBound(dt);
            }
            if (CordOn) UpdateCordDrag(s, dt);   // (R1250: 폰 러쉬 추가판's rope)
            else UpdateLassoDrag(s, dt);   // 10-26: a bishop's rope round its waist, or held taut by it
            UpdateHillStates(dt);     // a close guard on it, squashed and sliding (RagdollPawn.HillSkills.cs)
            if (qcThrough.Count > 0 || qcWalls != null) QcApart(dt);   // R1252: the queen and whoever lay where she came to stand (RagdollPawn.QueenChain.cs)
            UpdateBookStates(s, dt);  // touched, numb, a ghost, sent flying by a rook (RagdollPawn.BookSkills.cs)
            UpdateKitStates(s, dt);   // heavy feet, how long it has lain down (RagdollPawn.KitSkills.cs)
            TrackGetUp(s);
            // R146: a king's call answered (its own key), or the trip in to him.
            press = UpdateKingCallMate(s, press, dt);
            // 11-22: the support slot - the leader's G and its stand, the one called answering with its key and carried
            // (RagdollPawn.Support.cs).
            press = UpdateSupportLeader(s, press, dt);
            press = UpdateSupportMate(s, press, dt);
            if (supCarry)
            {
                DrawSkillMarks(s);
                return;
            }
            // R153: pulled in on a rook's chain.
            if (kingCarry || UpdateChainCarry(s, dt))
            {
                DrawSkillMarks(s);
                return;
            }
            // Plan 1-나 (RagdollPawn.SkillPlans.cs): a castling offered to this piece (its own key answers), a pin's rope on
            // it, the castling's flight.
            press = UpdatePlanMate(s, press, dt);
            UpdatePin(s, dt);
            if (UpdatePlanCarry(s, dt))
            {
                HideSkillMarks();
                return;
            }

            // R1034 (skill priority §4-5, D10): floored by a skill in this very step, a piece's skill under way makes this one
            // step more - what it was to hit this moment lands too - with the blow's speed put back after; it is cut in the
            // next step (RagdollPawn.SkillPriority.cs).
            bool sameMoment = StruckThisStep4 && State == PawnState.Ragdoll && !Floating && SkillRunning;
            if (skillStage != SkillStage.None && ((State == PawnState.Ragdoll && !sameMoment) || Floating))
            {
                // Floored (or in the water) mid-skill: it ends here, and the cooldown runs as if it had finished.
                Log($"{DisplayName}: {SkillName(skillPiece)} 끊김 ({(Floating ? "물" : "넘어짐")})");
                bool firedAlready = skillPiece == PieceKind.Bishop && skillStage == SkillStage.Active;
                ClearSkills();
                if (!firedAlready) StartCooldown(PieceCooldown(s));
            }

            // Each slot's skill, the old ones and the new, on whatever piece the loadout put it (RagdollPawn.SkillPlans.cs).
            if (sameMoment) KeepStruckSpeed4();
            RunSlots(s, press, confirm, cancel, dt);
            if (sameMoment) GiveBackStruckSpeed4();
            UpdateFeelKick(dt);   // the hand feel's recoil, bounce or lurch (RagdollPawn.HandFeel.cs)
            DrawSkillMarks(s);
        }

        void ClearSkills()
        {
            skillStage = SkillStage.None;
            stageTime = 0f;
            dashing = false;
            skillGrace = 0f;
            pawnBuffered = pawnStepHit = false;
            pawnStep = 0;
            pawnTarget = null;
            skillPressed = skillConfirm = skillCancel = false;
            aimLocked = false;
            knightTapped = false;
            knightTarget = knightCandidate = null;
            SkillDetail = Loc.T("");
            HideSkillMarks();
            ClearKingCall();
            ClearRookChain();
            ClearLasso();
            ClearCord();
            ClearPlanSkills();
        }

        float PieceCooldown(PawnRushSkillParams s) => skillPiece switch
        {
            PieceKind.Pawn => s.pawnCooldown,
            PieceKind.Knight => s.knightCooldown,
            PieceKind.Bishop => s.bishopCooldown,
            PieceKind.Rook => s.rookCooldown,
            PieceKind.Queen => s.queenCooldown,
            PieceKind.King => s.kingCooldown,
            _ => 0f,
        };

        void StartCooldown(float seconds)
        {
            // The kits' second version: an ultimate has no cooldown, its gauge is what it waits for (RagdollPawn.UltGauge.cs).
            if (UltSlotOnGauge(cdSlot))
            {
                cooldownTotal = skillCooldownLeft = 0f;
                return;
            }
            // The timing table's own seconds for the skill (PawnRushSkillTiming, 12-05; none in the game's bundle), else a set's
            // variant on its own cooldown (RagdollPawn.SetSkills.cs).
            seconds = TimedSeconds(SlotSkill(cdSlot), seconds);
            // The test bed's flat cooldown (2 s for quick tries) stands in for every piece's own.
            if (PawnRushSkills != null && PawnRushSkills.testCooldown > 0f) seconds = PawnRushSkills.testCooldown;
            seconds *= StageCooldown;   // the growing system's stage (the skill window)
            if (Loadout != null) seconds *= Loadout.CooldownFactor;   // the skill test's cooldown option (2026-11-27)
            cooldownTotal = Mathf.Max(0f, seconds);
            skillCooldownLeft = ChargedLeft(cdSlot, cooldownTotal);   // with charges, one spent (RagdollPawn.SkillCharges.cs)
        }

        /// <summary>Free to start a skill: on the ground, or anywhere for one that works in the air (the rook, the knight).
        /// A ghost (the opposite-coloured bishop, RagdollPawn.BookSkills.cs) starts none; nor does a flat or frozen piece
        /// (R1034, skill priority §4-6).</summary>
        bool CanStartSkill(bool inAir = false) =>
            State == PawnState.Active && !Climbing && rope == null && !Floating && !BeingHeld && !Squashed && !Staggered && bindLeft <= 0f
            && !chainCarry && ghostLeft <= 0f && !Returning4 && !CcBlocksStart4 && !PrayerHeldHere
            && (hookPhase == HookPhase.None || hookPhase == HookPhase.Held) && ChargeReady(cdSlot)   // (a charge there: RagdollPawn.SkillCharges.cs)
            && (inAir || Grounded || coyote > 0f);

        bool OnFloor => Grounded || coyote > 0f;

        static Vector3 FlatDir(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }

        void TrackGetUp(PawnRushSkillParams s)
        {
            if (skillSeenState == PawnState.GettingUp && State == PawnState.Active)
            {
                getUpGuardLeft = pendingGuard > 0f ? pendingGuard : s.getUpGuard;
                pendingGuard = 0f;
            }
            skillSeenState = State;
        }

        Vector3 AimFlat()
        {
            Vector3 a = Flat(input.aim);
            return a.sqrMagnitude > 1e-4f ? a.normalized : Flat(facing).normalized;
        }

        Vector3 MoveOrAim()
        {
            Vector3 m = Flat(skillMoveRaw);
            return m.sqrMagnitude > 0.04f ? m.normalized : AimFlat();
        }

        bool IsAllyOf(RagdollPawn other) => team != Teams.None && other.team == team;
        bool IsEnemyOf(RagdollPawn other) => Teams.AreEnemies(team, other.team);
        bool DownedForHelp => State == PawnState.Ragdoll && !Diving;

        /// <summary>Angle between the line the other piece faces along (front or back alike) and the way this
        /// one came in, 0..90 degrees (DESIGN §3.2).</summary>
        static float AxisAngle(RagdollPawn other, Vector3 dir)
        {
            Vector3 f = Flat(other.facing);
            if (f.sqrMagnitude < 1e-4f) f = Flat(other.bodies[0].transform.forward);
            float a = Vector3.Angle(f, dir);
            return a > 90f ? 180f - a : a;
        }

        /// <summary>What a skill does to the piece it hits (DESIGN §2.3-2.4): a knockdown is the skill's to
        /// give, not the impact's; a piece that is down is only pushed, one just up only staggers. <paramref name="hold"/>:
        /// how long a knockdown keeps it down (0: getUpDelay).</summary>
        /// <param name="edgeSafe">A basic's push (11-24, KITS 6.13): the piece hit stops edgeGap short of an edge
        /// (RagdollPawn.SetThree.cs, the system's safety rule); a mid or high skill's goes over.</param>
        string SkillHit(RagdollPawn target, Vector3 push, bool knockdown, string cause, bool covered = false, float hold = 0f, bool edgeSafe = false, bool flop = false)
        {
            skillHitFloored = false;
            if (target == null || target.NetworkPuppet) return "-";
            if (target.SkillUntargetable)
            {
                // On its way in to a king (R146), just respawned or on the finish pad (R153): nothing takes.
                target.LastSkillHit = $"{cause}: 스킬 대상 아님";
                return "대상 아님";
            }
            if (target.CurrentCc == Cc4.Frozen)
            {
                // 핀!'s 멈춤 (USER_SKILLS 3장): a frozen piece is not pushed.
                target.LastSkillHit = $"{cause}: 멈춤 (밀리지 않음)";
                return "멈춤";
            }
            if (target.JyGiantNow)
            {
                // 거대화 (USER_SKILLS 4.4): nothing pushes a giant.
                target.LastSkillHit = $"{cause}: 거인 (밀리지 않음)";
                return "거인";
            }
            float guardStagger = PawnRushSkills != null ? PawnRushSkills.guardStagger : 0.3f;
            // R1252: a mere push has the queen over while she gathers strength for a blow or gets her breath back (QcOpen).
            if (!knockdown && target.QcOpen && IsEnemyOf(target) && Flat(push).sqrMagnitude > 1f) knockdown = true;
            push *= StagePower;   // the growing system's stage (the skill window)
            // A close guard (근접 호위, RagdollPawn.HillSkills.cs): the piece that gave it is covered by a guarded teammate
            // standing near it, who takes the hit instead; a guarded piece only staggers and gives a little.
            var cover = covered ? null : target.WardCover();
            if (cover != null)
            {
                target.LastSkillHit = $"{cause}: {cover.DisplayName}이(가) 대신 막음";
                SkillHit(cover, push, knockdown, cause, true, hold, edgeSafe, flop);
                skillHitFloored = false;   // (the one aimed at was not)
                return $"{cover.DisplayName}이(가) 대신 막음";
            }
            if (edgeSafe) target.GuardEdge();
            PawnRushBlame.NoteSkillHit(this, target, cause);   // 12-05, the tease loop's blame: an enemy's skill touched it
            if (target.wardLeft > 0f && target.State != PawnState.Ragdoll)
            {
                target.TakeHit(Flat(push), 0f, 0f, false);   // (TakeHit scales a guarded piece's push down)
                target.Stagger(PawnRushSkills != null ? PawnRushSkills.wardStagger : 0.2f);
                target.LastSkillHit = $"{cause}: 호위로 버팀";
                return "호위로 버팀 (밀림만 조금)";
            }
            if (target.GiantSturdy) return "거인이라 꿈쩍 안 함";   // R1259
            string result;
            // R1034 (D9): a hindrance's longer throw (쪼꼬미, 헤롱헤롱) goes no farther than 12 m (RagdollPawn.SkillPriority.cs).
            Vector3 thrown = target.CapAmplified4(push * target.PushScale, push * (target.PushScale / Mathf.Max(0.01f, target.CcPushScale)));
            if (knockdown && target.State == PawnState.Ragdoll)
            {
                target.AddVelocity(thrown);
                result = "이미 넘어져 있어 밀림만";
                skillHitFloored = true;
            }
            else if (knockdown && target.CurrentCc == Cc4.Flat)
            {
                // R1034 (skill priority §4-4 rule 7): flat already - it is only pushed, never knocked down.
                target.AddVelocity(thrown);
                result = "납작이라 밀림만";
            }
            else if (knockdown && target.getUpGuardLeft > 0f)
            {
                target.TakeHit(Flat(push), 0f, 0f, false);
                target.Stagger(guardStagger);
                result = "기상 보호 → 휘청";
            }
            else if (knockdown)
            {
                // A real flop must run before Knockdown: GiveFlop4 deliberately rejects a second fall.
                if (flop)
                {
                    if (!target.GiveCc(Cc4.Flop, hold, this)) return "콰당 차단";
                }
                else target.Knockdown(cause, hold);
                target.AddVelocity(thrown);
                target.struckStep4 = StepCount;   // (R1034, skill priority §4-5: its own hit of this very step still lands)
                result = "넘어짐";
                skillHitFloored = true;
                if (IsEnemyOf(target)) target.GaugeKnocked(this);   // floored by an enemy's skill: its gauge fills (UltGauge)
            }
            else
            {
                target.TakeHit(push, 0f, 0f, false);
                result = "밀림";
            }
            // A piece in the air on a thrown arc (a knight's leap) flies on from the new speed.
            if (target.launched) target.carryVel += Flat(thrown);
            PlayLogHit(target, cause, result);   // the match play log (RagdollPawn.PlayLog.cs; nothing else listens)
            target.LastSkillHit = $"{cause}: {result}";
            return result;
        }

        // ---------------------------------------------------------------- dashes

        void StartDash(float speed, float seconds)
        {
            // D2: never slower than it was going along the line.
            float along = Vector3.Dot(Flat(bodies[0].linearVelocity) - carryVel, skillDir);
            dashBase = Mathf.Max(speed, along);
            dashLeft = seconds;
            dashing = true;
            facing = FlatDir(skillDir);
        }

        void DriveDash(float dt)
        {
            Vector3 own = Flat(bodies[0].linearVelocity) - carryVel;
            Vector3 want = skillDir * dashBase;
            AddVelocity(want - own);
            anchorVel = want + carryVel;
            Vector3 hp = bodies[0].position;
            anchorPos = new Vector3(hp.x + anchorVel.x * dt, anchorPos.y, hp.z + anchorVel.z * dt);
            anchor.MovePosition(anchorPos);
            facing = skillDir;
        }

        void EndDash()
        {
            if (!dashing) return;
            dashing = false;
            skillGrace = 0.3f;
        }

        /// <summary>Stopped dead (a wall): the speed goes, the anchor stays on the body.</summary>
        void HaltDash()
        {
            EndDash();
            Vector3 own = Flat(bodies[0].linearVelocity) - carryVel;
            AddVelocity(-own);
            anchorVel = carryVel;
            Vector3 hp = bodies[0].position;
            anchorPos = new Vector3(hp.x, anchorPos.y, hp.z);
            anchor.MovePosition(anchorPos);
        }

        /// <summary>Something solid and upright right ahead of the chest (pieces and loose bodies do not count).</summary>
        bool WallAhead(float distance, out RaycastHit wall)
        {
            wall = default;
            Vector3 from = bodies[(int)BodyId.Chest].position - skillDir * 0.1f;
            int n = Physics.SphereCastNonAlloc(from, 0.28f, skillDir, hits, distance + 0.1f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance <= 0f || ownSet.Contains(h.collider) || ColliderOwner.ContainsKey(h.collider) || PassesThrough(h.collider)) continue;
                var rb = h.collider.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                if (Mathf.Abs(h.normal.y) > 0.5f) continue;   // floor, ramp
                if (h.distance >= best) continue;
                best = h.distance;
                wall = h;
                found = true;
            }
            return found;
        }

        // ---------------------------------------------------------------- pawn: first two steps (§3)

        void UpdatePawnSkill(PawnRushSkillParams s, bool press, float dt)
        {
            switch (skillStage)
            {
                case SkillStage.None:
                    if (press && CanStartSkill())
                    {
                        SkillUses++;
                        pawnHelped = false;
                        PawnStep(s, 1);
                    }
                    break;
                case SkillStage.Active:
                    if (pawnStep == 1)
                    {
                        if (press) pawnBuffered = true;
                        pawnTarget = pawnSteer ? null : SeekTarget(s);
                    }
                    else SteerToTarget();
                    if (WallAhead(dashBase * dt + 0.25f, out _)) dashLeft = 0f;   // a wall ends the step, no stagger
                    else
                    {
                        DriveDash(dt);
                        PawnStepHits(s);
                        dashLeft -= dt;
                    }
                    if (dashLeft <= 0f)
                    {
                        EndDash();
                        if (pawnStep == 1)
                        {
                            skillStage = SkillStage.Link;
                            stageTime = 0f;
                            SkillDetail = pawnTarget != null ? Loc.F("연결 (키 한 번 더 → {0})", pawnTarget.DisplayName) : Loc.T("연결 (대상 없음)");
                        }
                        else
                        {
                            // The hand feel: the second step went for an enemy and touched nobody - the swish, and the pawn
                            // lurches on past where it meant to stop.
                            if (!pawnStepHit && pawnTarget != null && IsEnemyOf(pawnTarget))
                            {
                                FeelMiss(FeetPoint, skillDir);
                                FeelKick(skillDir, s.feelKickMiss);
                            }
                            FinishPawn(s, true);
                        }
                    }
                    break;
                case SkillStage.Link:
                    stageTime += dt;
                    if (pawnSteer)
                    {
                        // The skill pool's P-기1 (RagdollPawn.PoolSkills.cs): the second step goes for nobody; the move keys bend
                        // it, and it must come sooner.
                        SkillDetail = "연결 (키 한 번 더 · 이동 키로 꺾기)";
                        if (press) pawnBuffered = true;
                        if (pawnBuffered && stageTime >= s.pawnLinkMin && State == PawnState.Active && !Climbing) PawnStep(s, 2);
                        else if (stageTime > s.steerLinkMax) FinishPawn(s, false);
                        break;
                    }
                    // R153 (plan v0.3 §3): the second step only goes for someone: a downed teammate or a standing enemy in front.
                    pawnTarget = SeekTarget(s);
                    SkillDetail = pawnTarget != null ? Loc.F("연결 (키 한 번 더 → {0})", pawnTarget.DisplayName) : Loc.T("연결 (대상 없음)");
                    if (press) pawnBuffered = true;
                    if (pawnBuffered && stageTime >= s.pawnLinkMin && State == PawnState.Active && !Climbing && FunStepMayGo())   // (12-05 fun test: from the floor only, RagdollPawn.FunHud.cs)
                    {
                        if (pawnTarget != null) PawnStep(s, 2);
                        else
                        {
                            // Nothing to go for: the press is ignored (a short "no" sound), the link keeps waiting.
                            pawnBuffered = false;
                            if (Time.time - pawnFailAt > 0.25f)
                            {
                                pawnFailAt = Time.time;
                                Fx(SkillFxKind.SkillFail, null, FeetPoint, FlatDir(facing), (int)PieceKind.Pawn);
                                Log("폰: 두 번째 걸음 — 대상 없음 (무시)");
                            }
                        }
                    }
                    else if (stageTime > s.pawnLinkMax) FinishPawn(s, false);
                    break;
            }
        }

        /// <summary>The one the second step would go for: within pawnSeekAngle either side of the aim and pawnSeekRange, a
        /// downed teammate or a standing enemy, the nearest to the aim.</summary>
        RagdollPawn SeekTarget(PawnRushSkillParams s)
        {
            Vector3 aim = AimFlat(), me = bodies[0].position;
            RagdollPawn best = null;
            float bestAngle = s.pawnSeekAngle;
            foreach (var other in All)
            {
                if (other == null || other == this || other.SkillUntargetable || other.chainCarry) continue;
                bool ally = IsAllyOf(other);
                if (ally ? !other.DownedForHelp : !IsEnemyOf(other) || other.State != PawnState.Active) continue;
                // R819: where it is, or where this pawn's player saw it (online), whichever is nearer the aim.
                float angle = SeekAngle(s, aim, me, other.bodies[0].position);
                if (SeenBy(other, out var seen, out _, out _)) angle = Mathf.Min(angle, SeekAngle(s, aim, me, seen));
                if (angle > bestAngle) continue;
                best = other;
                bestAngle = angle;
            }
            return best;
        }

        /// <summary>How far off the aim (degrees) a piece at <paramref name="hips"/> is for the pawn's second step; past its reach
        /// or its height, more than any angle.</summary>
        static float SeekAngle(PawnRushSkillParams s, Vector3 aim, Vector3 me, Vector3 hips)
        {
            Vector3 d = hips - me;
            // R819: a target up in a jump (its hips about 0.9 m up) is still in front of the pawn (was 1.2 m both ways).
            if (d.y < -1.2f || d.y > s.pawnSeekUp || Flat(d).magnitude > s.pawnSeekRange) return float.MaxValue;
            return Vector3.Angle(aim, Flat(d));
        }

        /// <summary>The second step bends onto its target as it goes.</summary>
        void SteerToTarget()
        {
            if (pawnTarget == null || pawnStepHit) return;
            Vector3 d = Flat(pawnTarget.bodies[0].position - bodies[0].position);
            if (d.sqrMagnitude > 0.01f) skillDir = d.normalized;
        }

        void PawnStep(PawnRushSkillParams s, int n)
        {
            pawnStep = n;
            pawnBuffered = pawnStepHit = false;
            skillHitSet.Clear();
            float distance = s.pawnStepDistance;
            if (n == 2 && pawnTarget != null)
            {
                // Toward the target, at most pawnSeekStep; it stops on touching it.
                Vector3 d = Flat(pawnTarget.bodies[0].position - bodies[0].position);
                skillDir = d.sqrMagnitude > 0.01f ? d.normalized : MoveOrAim();
                distance = Mathf.Min(s.pawnSeekStep, d.magnitude + 0.3f);
            }
            else if (n == 2 && pawnSteer) skillDir = SteeredSecond(s);   // the pool's: bent by the move keys
            else skillDir = MoveOrAim();
            // The set 2안-a's passed pawn: the second step is a run of passedRun through the way (SetSkills).
            passedRun = n == 2 && pawnSteer && VariantNow == PawnRushSkillIds.PassedPawn;
            if (passedRun)
            {
                StartDash(s.passedSpeed, s.passedRun / Mathf.Max(0.1f, s.passedSpeed));
                skillStage = SkillStage.Active;
                stageTime = 0f;
                SkillDetail = "통과한 폰: 질주";
                Fx(SkillFxKind.PawnStep, null, FeetPoint, skillDir, n);
                return;
            }
            StartDash(s.pawnStepSpeed, distance / Mathf.Max(0.1f, s.pawnStepSpeed));
            skillStage = SkillStage.Active;
            stageTime = 0f;
            SkillDetail = n == 1 ? Loc.T("첫 걸음") : Loc.F("두 번째 걸음 → {0}", pawnTarget != null ? pawnTarget.DisplayName : "?");
            Fx(SkillFxKind.PawnStep, pawnTarget, FeetPoint, skillDir, n);
        }

        void FinishPawn(PawnRushSkillParams s, bool bothSteps)
        {
            skillStage = SkillStage.None;
            SkillDetail = Loc.T("");
            float cooldown = bothSteps ? s.pawnCooldown : pawnSteer ? s.steerOneStepCooldown : s.pawnCooldownOneStep;
            if (pawnHelped) cooldown -= s.helpCooldownCut;
            StartCooldown(cooldown);
        }

        void PawnStepHits(PawnRushSkillParams s)
        {
            Vector3 at = bodies[(int)BodyId.Chest].position + skillDir * 0.3f;
            int n = Physics.OverlapSphereNonAlloc(at, s.pawnHitRadius, skillOverlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (!ColliderOwner.TryGetValue(skillOverlap[i], out var other) || other == null || other == this
                    || skillHitSet.Contains(other)) continue;
                if (IsAllyOf(other))
                {
                    if (!other.DownedForHelp) continue;
                    skillHitSet.Add(other);
                    HelpUp(s, other);
                    // The second step stops on the teammate it went for.
                    if (pawnStep == 2 && other == pawnTarget) dashLeft = Mathf.Min(dashLeft, 0.02f);
                    continue;
                }
                if (!IsEnemyOf(other) || other.SkillUntargetable) continue;
                // The set 2안-a's passed pawn: its second step runs through, shoving aside whoever is in the way (SetSkills).
                if (passedRun)
                {
                    skillHitSet.Add(other);
                    PassedShove(s, other);
                    continue;
                }
                if (pawnStepHit) continue;
                PawnStepHit(s, other, "");
            }
            if (pawnStepHit || passedRun) return;   // (the passed pawn only shoves aside)
            // R819 (사용자 "뛰고 계속 움직이니까 스킬이 안 걸릴 때도 있어"): the sphere above sits at chest height (0.5 m), so an
            // enemy up in a jump went over it, and online the host's enemy was a step past where the pawn's player saw it.
            // An enemy whose body (hips to head) is within pawnHitBody across the ground of the step's front, from just under
            // the pawn's hips up to pawnHitUp over them, is hit too - where it is, or (online) where its player saw it.
            Vector3 me = bodies[0].position;
            foreach (var other in All)
            {
                if (other == null || other == this || skillHitSet.Contains(other) || !IsEnemyOf(other) || other.SkillUntargetable
                    || other.State == PawnState.Ragdoll || other.chainCarry || other.kingCarry) continue;
                bool reach = StepReaches(s, at, me, other.bodies[0].position, other.bodies[(int)BodyId.Head].position);
                string how = "";
                if (!reach && SeenBy(other, out var seenHips, out _, out var seenHead) && StepReaches(s, at, me, seenHips, seenHead))
                {
                    reach = true;
                    how = " (보인 자리)";
                }
                if (!reach) continue;
                PawnStepHit(s, other, how);
                return;
            }
        }

        /// <summary>R819: the step's front at <paramref name="at"/> meets a piece whose hips and head are here.</summary>
        static bool StepReaches(PawnRushSkillParams s, Vector3 at, Vector3 me, Vector3 hips, Vector3 head)
        {
            float up = hips.y - me.y;
            if (up < -0.5f || up > s.pawnHitUp) return false;
            Vector3 body = Vector3.Lerp(hips, head, 0.5f);
            return Flat(body - at).magnitude <= s.pawnHitBody;
        }

        void PawnStepHit(PawnRushSkillParams s, RagdollPawn other, string how)
        {
            skillHitSet.Add(other);
            pawnStepHit = true;
            float angle = AxisAngle(other, skillDir);
            bool diagonal = angle > s.pawnFrontAngle && angle <= s.pawnDiagonalAngle;
            string result = diagonal
                ? SkillHit(other, skillDir * s.pawnKnockPush + Vector3.up * s.pawnKnockLift, true, "폰 대각", false, pawnSteer ? StepKnockNow(s) : 0f, s.basicEdgeSafe)
                : SkillHit(other, skillDir * s.pawnFrontPush, false, "폰 정면", false, 0f, s.basicEdgeSafe);
            string kind = diagonal ? "대각" : angle > s.pawnDiagonalAngle ? "바로 옆" : "곧게";
            Fx(SkillFxKind.PawnHit, other, SkillContact(other), skillDir, diagonal ? 1 : 0);
            Log($"폰 {pawnStep}걸음 → {other.DisplayName}: {kind} {angle:0}° → {result}{how}");
            // The step stops on the piece it hit; the pawn itself takes nothing back (폰 불이익 없음). JY-skill-lab's hand
            // feel: the hit stop, and the pawn bounces back off it once the step is over (RagdollPawn.HandFeel.cs).
            dashLeft = Mathf.Min(dashLeft, 0.02f);
            FeelHit(other, SkillContact(other), skillDir, diagonal ? FeelHard : FeelWeak);
            FeelKick(-skillDir, s.feelKickBounce);
        }

        void HelpUp(PawnRushSkillParams s, RagdollPawn ally)
        {
            if (ally.State == PawnState.Ragdoll) ally.BeginGetUp(ally.P);
            ally.pendingGuard = s.helpGuard;
            pawnHelped = true;
            Fx(SkillFxKind.PawnHelp, ally, ally.bodies[0].position, skillDir);
            Log($"폰 → {ally.DisplayName}: 부축 — 바로 일어남, 기상 보호 {s.helpGuard:0.#}초, 내 쿨 −{s.helpCooldownCut:0.#}초");
        }

        // ---------------------------------------------------------------- knight: fork leap (R153, plan v0.3 §7)

        void UpdateKnightSkill(PawnRushSkillParams s, bool press, float dt)
        {
            switch (skillStage)
            {
                case SkillStage.None:
                    // The enemy its key would leap at, every step (its icon lights only with one, its ring shows over it).
                    knightCandidate = State == PawnState.Active ? FindKnightTarget(s, input.aim) : null;
                    if (!press) break;
                    if (!CanStartSkill(true)) break;
                    if (knightCandidate == null)
                    {
                        // Nothing to leap at: the key is ignored (a short "no" sound), no cooldown.
                        Fx(SkillFxKind.SkillFail, null, FeetPoint, FlatDir(facing), (int)PieceKind.Knight);
                        Log("나이트: 대상 없음 (무시)");
                        break;
                    }
                    SkillUses++;
                    knightTarget = knightCandidate;
                    knightCandidate = null;
                    if (!OnFloor)
                    {
                        // In the air too, with a target: it leaps on from where it is, at once.
                        KnightLeap(s);
                        break;
                    }
                    skillStage = SkillStage.Windup;
                    stageTime = 0f;
                    SkillDetail = Loc.F("준비 (뒷발로 섬) → {0}", knightTarget.DisplayName);
                    break;
                case SkillStage.Windup:
                    // Not rooted: a running knight keeps its speed into the leap (D2).
                    stageTime += dt;
                    if (stageTime >= s.knightWindup) KnightLeap(s);
                    break;
                case SkillStage.Active:
                {
                    stageTime += dt;
                    knightAir += dt;
                    if (knightTarget != null && !knightTapped) SteerKnight(s, dt);
                    KnightStomp(s);
                    if (Climbing || rope != null)
                    {
                        // Caught a ledge on the way: the leap ends there, no landing shock.
                        skillStage = SkillStage.None;
                        SkillDetail = Loc.T("");
                        knightTarget = null;
                        StartCooldown(s.knightCooldown);
                    }
                    else if (knightAir > 0.2f && Grounded)
                    {
                        // R646: came down without the head but right on top of its target (it jumped under the knight or
                        // ducked out of the window at the last moment): that still takes it.
                        var t = knightTarget;
                        if (!knightTapped && t != null && t.State == PawnState.Active && !skillHitSet.Contains(t))
                        {
                            Vector3 d = t.bodies[0].position - bodies[0].position;
                            if (Flat(d).magnitude <= s.knightLandCatch && Mathf.Abs(d.y) <= 1.5f)
                            {
                                var h = t.bodies[(int)BodyId.Head];
                                var hc = h.GetComponent<Collider>();
                                StompOn(t, new Vector3(h.position.x, hc != null ? hc.bounds.max.y : h.position.y + 0.12f, h.position.z), s, false);
                            }
                        }
                        KnightLand(s);
                        skillStage = SkillStage.Recovery;
                        stageTime = 0f;
                        SkillDetail = Loc.T("착지 후딜");
                        knightCandidate = knightTarget = null;
                    }
                    break;
                }
                case SkillStage.Recovery:
                    stageTime += dt;
                    if (stageTime >= s.knightLandRecovery)
                    {
                        skillStage = SkillStage.None;
                        SkillDetail = Loc.T("");
                        StartCooldown(s.knightCooldown);
                    }
                    break;
            }
        }

        /// <summary>The enemy a knight's key would leap at, looking along <paramref name="aim"/>: standing, within
        /// knightTargetAngle either side of the aim, knightTargetMin..Max across the ground, knightTargetHeight up or down, not
        /// hidden behind a wall; the one nearest the aim (the middle of the screen). Any PC can ask (the knight's own screen
        /// shows it before the host answers).</summary>
        public RagdollPawn FindKnightTarget(PawnRushSkillParams s, Vector3 aim)
        {
            if (s == null) return null;
            Vector3 flatAim = Flat(aim);
            flatAim = flatAim.sqrMagnitude > 1e-4f ? flatAim.normalized : Flat(facing).normalized;
            Vector3 me = bodies[0].position, eye = bodies[(int)BodyId.Head].position;
            RagdollPawn best = null;
            float bestAngle = s.knightTargetAngle;
            foreach (var other in All)
            {
                if (other == null || other == this || !IsEnemyOf(other) || other.State != PawnState.Active || other.SkillUntargetable
                    || other.chainCarry || other.kingCarry) continue;
                // R819: where it is, or (online, on the host) where this knight's player saw it - the knight's own screen
                // lit the target from that picture, and a running enemy was often past the 9 m or the 60° by the press.
                Vector3 head = other.bodies[(int)BodyId.Head].position;
                float angle = KnightAngle(s, flatAim, me, other.bodies[0].position);
                if (SeenBy(other, out var seenHips, out _, out var seenHead))
                {
                    float seen = KnightAngle(s, flatAim, me, seenHips);
                    if (seen < angle && ClearSight(eye, seenHead))
                    {
                        angle = seen;
                        head = seenHead;
                    }
                }
                if (angle > bestAngle) continue;
                if (!ClearSight(eye, head)) continue;
                best = other;
                bestAngle = angle;
            }
            return best;
        }

        /// <summary>How far off the aim (degrees) a piece at <paramref name="hips"/> is for the knight's leap; out of its range or
        /// its height difference, more than any angle.</summary>
        static float KnightAngle(PawnRushSkillParams s, Vector3 flatAim, Vector3 me, Vector3 hips)
        {
            Vector3 d = hips - me;
            float across = Flat(d).magnitude;
            if (across < s.knightTargetMin || across > s.knightTargetMax || Mathf.Abs(d.y) > s.knightTargetHeight) return float.MaxValue;
            return Vector3.Angle(flatAim, Flat(d));
        }

        /// <summary>Nothing solid (pieces and loose things do not count) between two points.</summary>
        bool ClearSight(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 0.05f) return true;
            int n = Physics.RaycastNonAlloc(from, d / length, hits, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c == null || ownSet.Contains(c) || ColliderOwner.ContainsKey(c) || PassesThrough(c)) continue;
                var rb = c.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                return false;
            }
            return true;
        }

        /// <summary>The leap at the target's head: the time it takes from the distance (knightFlightNear..Far), the speed to
        /// come down on its head at the end of it.</summary>
        void KnightLeap(PawnRushSkillParams s)
        {
            bool fromFloor = OnFloor;   // (the launch below takes it off the floor)
            var target = knightTarget;
            float g = Mathf.Max(0.01f, -Physics.gravity.y);
            Vector3 p = bodies[0].position;
            knightSpot = target != null ? StompPoint(target) : p + AimFlat() * s.knightTargetMax;
            float across = Flat(knightSpot - p).magnitude;
            float u = Mathf.InverseLerp(s.knightTargetMin, s.knightTargetMax, across);
            knightFlight = Mathf.Lerp(s.knightFlightNear, s.knightFlightFar, u);
            skillDir = Flat(knightSpot - p).sqrMagnitude > 1e-4f ? Flat(knightSpot - p).normalized : AimFlat();
            knightAcross = across / Mathf.Max(0.2f, knightFlight);
            Launch(LeapVelocity(p, knightSpot, knightFlight, s.knightHeight));
            facing = skillDir;
            knightAir = 0f;
            knightTapped = false;
            skillHitSet.Clear();
            skillStage = SkillStage.Active;
            stageTime = 0f;
            SkillDetail = target != null ? Loc.F("도약 → {0}", target.DisplayName) : Loc.T("도약");
            Fx(SkillFxKind.KnightLeap, target, p - Vector3.up * standHeight, skillDir, fromFloor ? 0 : 1);
            if (target != null) Fx(SkillFxKind.KnightHome, target, knightSpot, skillDir);
            Log($"나이트: {(target != null ? target.DisplayName : "?")}에게 도약 ({across:0.0} m, 체공 {knightFlight:0.00}초)");
        }

        /// <summary>The speed that takes the hips from <paramref name="from"/> to <paramref name="to"/> in <paramref name="time"/>
        /// seconds under gravity, the top kept within <paramref name="height"/> over the higher end.</summary>
        static Vector3 LeapVelocity(Vector3 from, Vector3 to, float time, float height)
        {
            float g = Mathf.Max(0.01f, -Physics.gravity.y);
            time = Mathf.Max(0.2f, time);
            Vector3 across = Flat(to - from) / time;
            float vy = (to.y - from.y + 0.5f * g * time * time) / time;
            float top = Mathf.Max(from.y, to.y) + height;
            float most = Mathf.Sqrt(2f * g * Mathf.Max(0.05f, top - from.y));
            return across + Vector3.up * Mathf.Min(vy, most);
        }

        /// <summary>In the air the spot it comes down on moves toward where its target is now, at most knightCorrection m/s;
        /// the flight is worked out again each step for the time it has left (a target that dodges far enough is missed).</summary>
        void SteerKnight(PawnRushSkillParams s, float dt)
        {
            var target = knightTarget;
            if (target != null && target.State == PawnState.Active && !target.SkillUntargetable && !target.chainCarry)
            {
                Vector3 want = StompPoint(target);
                Vector3 move = Flat(want - knightSpot);
                float step = s.knightCorrection * dt;
                if (move.sqrMagnitude > step * step) move = move.normalized * step;
                knightSpot += move;
                knightSpot.y = Mathf.MoveTowards(knightSpot.y, want.y, s.knightCorrection * dt);
            }
            float left = knightFlight - knightAir;
            float most = knightAcross + s.knightCorrection;
            if (left < 0.12f)
            {
                // The last moment, and past its time: across the ground only, onto its spot (a miss comes down where it
                // was going, not past it).
                // (Not a fresh launch: that would keep the feet from ever counting as landed.)
                if (OnFloor) return;
                Vector3 onto = Flat(knightSpot - bodies[0].position) / Mathf.Max(0.08f, left);
                if (onto.sqrMagnitude > most * most) onto = onto.normalized * most;
                AddVelocity(onto - Flat(bodies[0].linearVelocity));
                if (launched) carryVel = anchorVel = onto;
                return;
            }
            // Never faster across the ground than the leap's own speed plus the correction (a far dodge is missed).
            Vector3 v = LeapVelocity(bodies[0].position, knightSpot, left, s.knightHeight);
            Vector3 flat = Flat(v);
            if (flat.sqrMagnitude > most * most) v = flat.normalized * most + Vector3.up * v.y;
            Launch(v);
        }

        void KnightStomp(PawnRushSkillParams s)
        {
            if (knightTapped) return;
            Vector3 feet = bodies[0].position - Vector3.up * standHeight;
            float vy = bodies[0].linearVelocity.y;
            foreach (var other in All)
            {
                if (other == null || other == this || !IsEnemyOf(other) || other.State == PawnState.Ragdoll || skillHitSet.Contains(other)) continue;
                // R129: judged against the head, closing on each other counts; the target a little more readily.
                bool locked = other == knightTarget;
                // R646 (승규 님 "상대가 점프를 하면 그게 상쇄가 돼"): the locked target is not judged by speeds at all (its jump
                // straight up into the knight's hooves used to make it "not closing" and the stomp was skipped).
                float closing = vy - other.bodies[0].linearVelocity.y;
                if (!locked && (vy > 1f || closing > -1f)) continue;
                var headCollider = other.bodies[(int)BodyId.Head].GetComponent<Collider>();
                Vector3 head = other.bodies[(int)BodyId.Head].position;
                float top = headCollider != null ? headCollider.bounds.max.y : head.y + 0.12f;
                // R646: the locked target's window is wider (knightLock*), so a jump or a landing under the knight still counts,
                // and so does the knight's body simply meeting its head (it jumped up into the knight).
                float reach = s.knightStompReach + (locked ? s.knightLockReach : 0.1f);
                bool onHead = Flat(feet - head).magnitude <= reach && feet.y >= top - (locked ? s.knightLockBelow : 0.25f)
                              && feet.y <= top + (locked ? s.knightLockAbove : 0.35f);
                bool touching = locked && Vector3.Distance(bodies[0].position, head) <= s.knightLockContact;
                if (!onHead && !touching) continue;
                StompOn(other, new Vector3(head.x, top, head.z), s, true);
                return;
            }
        }

        /// <summary>The head is taken: R646 (승규 님 "머리 찍기를 한 후 상대가 해롱해롱을 좀 더 길게 … 넘어지면 안되고 일어나 있어야 돼")
        /// the piece is not knocked over; it stays on its feet, its jump cut short, swaying with no control for knightStompDaze
        /// seconds (the stagger). In the air the knight bounces up off it and comes down beside it.</summary>
        void StompOn(RagdollPawn other, Vector3 headTop, PawnRushSkillParams s, bool bounce)
        {
            skillHitSet.Add(other);
            string result = KnightDaze(other, s);
            Fx(SkillFxKind.KnightStomp, other, headTop, Flat(facing));
            knightTapped = true;
            knightTarget = null;
            if (bounce)
            {
                // A tap on the head, up off it, then down right beside it.
                Launch(Flat(facing) * s.knightStompHop + Vector3.up * s.knightStompBounce);
                knightSpot = PredictLanding(bodies[0].position, bodies[0].linearVelocity, Mathf.Max(0.01f, -Physics.gravity.y));
            }
            SkillDetail = Loc.T("머리 찍고 착지");
            Log($"나이트 → {other.DisplayName}: 머리 찍기 → {result}" + (bounce ? ", 바로 옆에 착지" : " (착지하며)"));
        }

        string KnightDaze(RagdollPawn other, PawnRushSkillParams s)
        {
            const string cause = "나이트 머리 찍기";
            if (other == null || other.NetworkPuppet) return "-";
            if (other.SkillUntargetable)
            {
                other.LastSkillHit = $"{cause}: 스킬 대상 아님";
                return "대상 아님";
            }
            // Its jump is cancelled: no more rising (it comes back down onto its feet).
            float up = other.bodies[0].linearVelocity.y;
            if (up > 0f) other.AddVelocity(Vector3.down * up);
            string result = other.Stagger(s.knightStompDaze) ? $"선 채로 해롱해롱 {s.knightStompDaze:0.#}초" : "해롱해롱 안 걸림";
            other.LastSkillHit = $"{cause}: {result}";
            return result;
        }

        /// <summary>Where the hips must be for the feet to come down on top of <paramref name="target"/>'s head.</summary>
        Vector3 StompPoint(RagdollPawn target)
        {
            var head = target.bodies[(int)BodyId.Head];
            var col = head.GetComponent<Collider>();
            float top = col != null ? col.bounds.max.y : head.position.y + 0.12f;
            return new Vector3(head.position.x, top - 0.05f + standHeight, head.position.z);
        }

        /// <summary>The landing: only after a head was taken, the other enemies close by stagger (the fork); a miss comes down
        /// on its last spot with nothing (plan v0.3 §7.2). Either way a bishop's wire under it snaps.</summary>
        void KnightLand(PawnRushSkillParams s)
        {
            Vector3 feet = bodies[0].position - Vector3.up * standHeight;
            int staggered = 0;
            if (knightTapped)
                foreach (var other in All)
                {
                    if (other == null || other == this || !IsEnemyOf(other) || other.State != PawnState.Active || other.SkillUntargetable) continue;
                    Vector3 d = other.bodies[0].position - bodies[0].position;
                    if (Flat(d).magnitude > s.knightLandRadius || Mathf.Abs(d.y) > 1f) continue;
                    if (other.Stagger(s.knightLandStagger))
                    {
                        staggered++;
                        other.LastSkillHit = "나이트 포크: 휘청";
                    }
                }
            int wires = SkillTripwire.BreakNear(feet, s.knightLandRadius, team);
            Fx(SkillFxKind.KnightLand, null, feet, Flat(facing), staggered, s.knightLandRadius);
            Log(knightTapped
                ? $"나이트: 착지 — 포크 {staggered}명 휘청 {s.knightLandStagger:0.##}초" + (wires > 0 ? $" · 밧줄 {wires}개 파괴" : "")
                : "나이트: 빗나감 — 마지막 착지점에 착지 (휘청 없음)" + (wires > 0 ? $" · 밧줄 {wires}개 파괴" : ""));
        }

        // ---------------------------------------------------------------- bishop: crossed tripwire (§5)

        void UpdateBishopSkill(PawnRushSkillParams s, bool press, bool confirm, bool cancel, float dt)
        {
            if (s.bishopRope)
            {
                if (CordOn) UpdateBishopCord(s, press, confirm, cancel, dt);   // R1250: the real rope (RagdollPawn.BishopCord.cs)
                else UpdateBishopLasso(s, press, confirm, cancel, dt);   // 10-26: the X rope (RagdollPawn.BishopLasso.cs)
                return;
            }
            switch (skillStage)
            {
                case SkillStage.None:
                    if (press && CanStartSkill())
                    {
                        skillStage = SkillStage.Windup;
                        stageTime = 0f;
                        skillGrabLatch = skillGrabRaw;
                        SkillDetail = Loc.T("조준 (마우스로 위치, 좌클릭으로 설치, 우클릭이나 F로 취소)");
                        BishopAim(s);
                    }
                    break;
                case SkillStage.Windup:
                    // The see-through X follows the mouse within the range until the left click.
                    stageTime += dt;
                    BishopAim(s);
                    if (cancel || press)
                    {
                        if (cancel) skillGrabLatch = true;
                        ClearSkills();
                        Log("비숍: 조준 취소");
                    }
                    else if (confirm)
                    {
                        if (!bishopValid)
                        {
                            Log("비숍: 여기에는 깔 수 없어요 (바닥이 없거나 너무 가파름)");
                            break;
                        }
                        SkillUses++;
                        StartCooldown(s.bishopCooldown);
                        bishopFrom = bodies[(int)BodyId.Head].position + Vector3.up * 0.2f;
                        float range = Flat(bishopPoint - bodies[0].position).magnitude;
                        bishopFlight = Mathf.Max(0.08f, s.bishopFlight * Mathf.Clamp01(range / Mathf.Max(0.1f, s.bishopRange)));
                        skillStage = SkillStage.Active;
                        stageTime = 0f;
                        SkillDetail = Loc.T("실이 날아가는 중");
                    }
                    break;
                case SkillStage.Active:
                    stageTime += dt;
                    if (stageTime >= bishopFlight)
                    {
                        SkillTripwire.Spawn(this, bishopPoint, bishopYaw, s);
                        Log($"비숍: X자 밧줄 설치 ({Flat(bishopPoint - bodies[0].position).magnitude:0.0} m) — {s.bishopArm:0.#}초 뒤 무장");
                        skillStage = SkillStage.None;
                        SkillDetail = Loc.T("");
                    }
                    break;
            }
        }

        /// <summary>Where the camera's aim meets the floor within range; past the range, the floor under the
        /// range's end. The X lies along the way the bishop looks (no turning it, v0.1).</summary>
        void BishopAim(PawnRushSkillParams s)
        {
            Vector3 head = bodies[(int)BodyId.Head].position;
            Vector3 aim = input.aim.sqrMagnitude > 1e-4f ? input.aim.normalized : facing;
            bishopYaw = AimFlat();
            float minUp = Mathf.Cos(s.bishopMaxSlope * Mathf.Deg2Rad);
            bishopValid = false;
            if (SolidRay(head, aim, s.bishopRange + 4f, out var hit) && hit.normal.y >= minUp
                && Flat(hit.point - bodies[0].position).magnitude <= s.bishopRange)
            {
                bishopPoint = hit.point;
                bishopValid = true;
                return;
            }
            // Looking level or up: the end of the range, dropped to the floor.
            float reach = s.bishopRange;
            if (SolidRay(head, bishopYaw, s.bishopRange, out var wall)) reach = Mathf.Max(0.5f, wall.distance - 0.3f);
            Vector3 far = head + bishopYaw * reach;
            if (SolidRay(far + Vector3.up * 1.5f, Vector3.down, 8f, out var floor) && floor.normal.y >= minUp)
            {
                bishopPoint = floor.point;
                bishopValid = true;
            }
        }

        // ---------------------------------------------------------------- rook: straight chain pull (R153) — RagdollPawn.RookChain.cs

        // ---------------------------------------------------------------- queen: ring shove (§7)

        void UpdateQueenSkill(PawnRushSkillParams s, bool press, float dt)
        {
            switch (skillStage)
            {
                case SkillStage.None:
                    if (press && CanStartSkill())
                    {
                        SkillUses++;
                        skillStage = SkillStage.Windup;
                        stageTime = 0f;
                        SkillDetail = Loc.T("예고 (빛이 조여듦)");
                    }
                    break;
                case SkillStage.Windup:
                    stageTime += dt;
                    if (stageTime >= s.queenWindup)
                    {
                        QueenBlast(s);
                        skillStage = SkillStage.Recovery;
                        stageTime = 0f;
                        SkillDetail = Loc.T("후딜 (검에 끌려 돎)");
                    }
                    break;
                case SkillStage.Recovery:
                    stageTime += dt;
                    if (stageTime >= s.queenRecovery)
                    {
                        skillStage = SkillStage.None;
                        SkillDetail = Loc.T("");
                        StartCooldown(s.queenCooldown);
                    }
                    break;
            }
        }

        void QueenBlast(PawnRushSkillParams s)
        {
            Vector3 c = bodies[0].position;
            int down = 0, pushed = 0, freed = 0;
            foreach (var other in All)
            {
                if (other == null || other == this || IsAllyOf(other) || !IsEnemyOf(other) || other.SkillUntargetable) continue;
                Vector3 d = Flat(other.bodies[0].position - c);
                float dist = QueenReach(s, c, other.bodies[0].position);
                // R819: online the queen's player saw the ring close round an enemy that had stepped out by the host's blast;
                // where the queen's screen had it counts too (the push still goes from where it is).
                bool seen = false;
                if (SeenBy(other, out var seenHips, out _, out _))
                {
                    float there = QueenReach(s, c, seenHips);
                    if (there < dist)
                    {
                        dist = there;
                        seen = true;
                    }
                }
                if (dist > s.queenRadius) continue;
                // R1195 (skill priority §4-2, R1034): the blast does not go through a wall; R1234: only a piece wholly behind it is
                // spared (a kerb, a rail or a corner's edge between the chests used to spare one standing in the open).
                if (!InSightBody4(other)) continue;
                freed += ReleaseGripOnAllies(other);
                Vector3 dir = d.magnitude > 0.05f ? d.normalized : Flat(facing).normalized;
                string result;
                if (dist <= s.queenInner)
                {
                    result = SkillHit(other, dir * s.queenInnerPush + Vector3.up * 1.5f, true, "퀸 안쪽 원");
                    down++;
                }
                else
                {
                    result = SkillHit(other, dir * s.queenOuterPush, false, "퀸 바깥 원");
                    pushed++;
                }
                Fx(SkillFxKind.QueenHit, other, other.bodies[0].position, dir, dist <= s.queenInner ? 1 : 0);
                Log($"퀸 → {other.DisplayName}: {dist:0.0} m ({(dist <= s.queenInner ? "안쪽" : "바깥")}{(seen ? ", 보인 자리" : "")}) → {result}");
            }
            int wires = SkillTripwire.BreakNear(c, s.queenRadius, team);
            blastFlash = 0.25f;
            Fx(SkillFxKind.QueenBlast, null, c - Vector3.up * standHeight, Flat(facing), down + pushed, s.queenRadius);
            Log($"퀸: 팔방 밀치기 — 안쪽 {down}명 · 바깥 {pushed}명" + (freed > 0 ? $" · 잡힌 아군 구출 {freed}" : "") + (wires > 0 ? $" · 밧줄 {wires}개 파괴" : ""));
        }

        /// <summary>R819: how far across the ground (m) a piece at <paramref name="hips"/> is from the queen's blast at
        /// <paramref name="c"/>; out of its height, more than any reach.</summary>
        static float QueenReach(PawnRushSkillParams s, Vector3 c, Vector3 hips)
        {
            if (Mathf.Abs(hips.y - c.y) > s.queenHeight) return float.MaxValue;
            return Flat(hips - c).magnitude;
        }

        /// <summary>The enemy lets go of any of this queen's allies it holds (the queen's "rescue").</summary>
        int ReleaseGripOnAllies(RagdollPawn enemy)
        {
            int n = 0;
            foreach (var hand in new[] { enemy.handL, enemy.handR })
            {
                if (hand == null || !hand.IsHolding || hand.HeldCollider == null) continue;
                if (!ColliderOwner.TryGetValue(hand.HeldCollider, out var held) || held == null || !IsAllyOf(held)) continue;
                hand.Release(0.5f);
                n++;
            }
            return n;
        }

        // ---------------------------------------------------------------- telegraphs

        void DrawSkillMarks(PawnRushSkillParams s)
        {
            float floorY = groundFound ? groundY : bodies[0].position.y - standHeight;
            Vector3 foot = new Vector3(bodies[0].position.x, floorY + 0.05f, bodies[0].position.z);
            HideSkillMarks();
            if (SkillMarksHidden) return;   // the effects draw them (design A, R90)
            switch (skillPiece)
            {
                case PieceKind.Rook when skillStage == SkillStage.Windup:
                {
                    // R153: the chain's aim, a see-through white line from the chest (everyone sees it), to a wall if one is nearer.
                    var line = new Color(1f, 1f, 1f, aimLocked ? 0.6f : 0.38f);
                    Vector3 from = ChainOrigin;
                    float length = s.rookChainRange;
                    if (SolidRay(from, skillDir, length, out var wall)) length = wall.distance;
                    SkillMarks.Segment(Mark(ref markA, "Rook chain aim"), from, from + skillDir * length, line, aimLocked ? 0.06f : 0.04f, false);
                    break;
                }
                case PieceKind.Rook when chainPhase != ChainPhase.None:
                    SkillMarks.Segment(Mark(ref markA, "Rook chain"), RookChainHand, chainTip, new Color(0.75f, 0.77f, 0.8f, 1f), 0.05f, false);
                    break;
                case PieceKind.Queen when skillStage == SkillStage.Windup:
                {
                    // In the gold of the blast's light, not the side's blue (R82: "불빛 색이랑 똑같은 색으로"); the
                    // effects send small lights up off these rings.
                    float t = Mathf.Clamp01(stageTime / Mathf.Max(0.01f, s.queenWindup));
                    var gold = SkillMarks.Gold;
                    SkillMarks.Circle(Mark(ref markA, "Queen outer"), foot, s.queenRadius, gold, 0.05f);
                    SkillMarks.Circle(Mark(ref markB, "Queen inner"), foot, s.queenInner, gold, 0.05f);
                    SkillMarks.Circle(Mark(ref markC, "Queen squeeze"), foot, Mathf.Lerp(s.queenRadius, 0.2f, t), gold, 0.14f);
                    break;
                }
                case PieceKind.Queen when blastFlash > 0f:
                {
                    float t = 1f - blastFlash / 0.25f;
                    SkillMarks.Circle(Mark(ref markD, "Queen blast"), foot, Mathf.Lerp(0.5f, s.queenRadius, t), SkillMarks.Gold, 0.18f);
                    break;
                }
                case PieceKind.Knight when skillStage == SkillStage.Active || knightCandidate != null:
                {
                    // Where it comes down (R82's turning white mark), until the tap on the head.
                    if (skillStage == SkillStage.Active && !knightTapped)
                    {
                        float high = Mathf.Clamp01((bodies[0].position.y - knightSpot.y - standHeight) / 2.5f);
                        SkillMarks.Reticle(Disc(ref markLanding, "Knight landing"), Disc(ref markLandingInner, "Knight landing inner"),
                            knightSpot, s.knightLandRadius, 0.55f * (1f + 0.35f * high), Time.time);
                    }
                    var marked = KnightMarked;
                    if (marked != null)
                    {
                        // The enemy it leaps at (R153 plan: a red dashed ring over its head), blinking while only found.
                        float a = knightTarget != null ? 1f : 0.55f + 0.45f * Mathf.Sin(Time.time * 14f);
                        var lockColor = new Color(SkillMarks.Target.r, SkillMarks.Target.g, SkillMarks.Target.b, a);
                        Vector3 over = marked.bodies[(int)BodyId.Head].position + Vector3.up * 0.45f;
                        SkillMarks.Circle(Mark(ref markC, "Knight lock"), over, 0.35f, lockColor, 0.06f);
                    }
                    break;
                }
                case PieceKind.Bishop when s.bishopRope && CordOn:
                {
                    if (skillStage == SkillStage.None) break;
                    Vector3 end = cordPhase != CordPhase.None ? cordTip : cordAim != null ? cordAim.LassoBelly : LassoHands + cordDir * s.bishopRopeRange;
                    SkillMarks.Segment(Mark(ref markC, "Bishop rope"), LassoHands, end, new Color(0.75f, 0.6f, 0.4f, cordOn != null ? 1f : 0.6f), 0.04f, false);
                    break;
                }
                case PieceKind.Bishop when s.bishopRope:
                {
                    // 10-26: the X rope, plain: a line from the hands to where it would go, or to where it is.
                    if (skillStage == SkillStage.None) break;
                    Vector3 hands = LassoHands;
                    Vector3 end = lassoPhase != LassoPhase.None ? lassoTip
                        : lassoAim != null ? lassoAim.LassoBelly : hands + lassoDir * s.bishopRopeRange;
                    SkillMarks.Segment(Mark(ref markC, "Bishop rope"), hands, end, new Color(0.75f, 0.6f, 0.4f, lassoPhase == LassoPhase.Hold ? 1f : 0.6f), 0.04f, false);
                    break;
                }
                case PieceKind.Bishop when skillStage == SkillStage.Windup:
                {
                    // The reach (close range) around the bishop, and the X where it would go: the two lines at shin
                    // height and the four pegs. R80: no blue (the reach and the floor shadow of the lines were the
                    // side's colour; the shadow is gone), the white lines thicker and stronger, still see-through.
                    SkillMarks.Circle(Mark(ref markE, "Bishop range"), foot, s.bishopRange, new Color(1f, 1f, 1f, 0.22f), 0.05f, 64);
                    if (!bishopValid) break;
                    Vector3 p = bishopPoint + Vector3.up * 0.04f, up = Vector3.up * s.bishopHeight;
                    float half = s.bishopLineLength * 0.5f;
                    Vector3 d1 = Quaternion.Euler(0f, 45f, 0f) * bishopYaw, d2 = Quaternion.Euler(0f, -45f, 0f) * bishopYaw;
                    var ghost = new Color(1f, 1f, 1f, 0.75f);
                    // A faint dark edge under the white lines: white on a light floor is hard to see otherwise.
                    var edge = new Color(0.05f, 0.08f, 0.19f, 0.2f);
                    SkillMarks.Segment(Mark(ref markC, "Bishop preview edge 1"), p - d1 * half + up, p + d1 * half + up, edge, 0.11f, false);
                    SkillMarks.Segment(Mark(ref markD, "Bishop preview edge 2"), p - d2 * half + up, p + d2 * half + up, edge, 0.11f, false);
                    SkillMarks.Segment(Mark(ref markA, "Bishop preview 1"), p - d1 * half + up, p + d1 * half + up, ghost, 0.06f, false);
                    SkillMarks.Segment(Mark(ref markB, "Bishop preview 2"), p - d2 * half + up, p + d2 * half + up, ghost, 0.06f, false);
                    markC.sortingOrder = markD.sortingOrder = -1;
                    markA.sortingOrder = markB.sortingOrder = 1;
                    Vector3[] ends = { p - d1 * half, p + d1 * half, p - d2 * half, p + d2 * half };
                    for (int i = 0; i < ends.Length; i++)
                        SkillMarks.Segment(Mark(ref markPegs[i], "Bishop preview peg"), ends[i], ends[i] + up + Vector3.up * 0.04f, ghost, 0.09f, false);
                    break;
                }
                case PieceKind.Bishop when skillStage == SkillStage.Active:
                {
                    float t = Mathf.Clamp01(stageTime / Mathf.Max(0.01f, bishopFlight));
                    Vector3 tip = Vector3.Lerp(bishopFrom, bishopPoint, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.8f);
                    SkillMarks.Segment(Mark(ref markC, "Bishop thread"), bishopFrom, tip, Color.white, 0.03f, false);
                    break;
                }
            }
        }

        /// <summary>The first floor (not a piece, not this rook) along a line, for the air charge's landing ring.</summary>
        bool FloorAlong(Vector3 from, Vector3 dir, float length, out Vector3 point)
        {
            point = default;
            int n = Physics.RaycastNonAlloc(from, dir, hits, length, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance >= best || ownSet.Contains(h.collider) || ColliderOwner.ContainsKey(h.collider) || h.normal.y < 0.5f) continue;
                best = h.distance;
                point = h.point;
            }
            return best < float.MaxValue;
        }

        /// <summary>
        /// The skills' part of the body pose (R80), from Pose before the hook's and the status' parts. The rook in the
        /// air (aiming, holding, charging): reaching up as it rises or charges upward, arms forward and head down
        /// diving as it falls or charges down, fists out in between. The knight kicking off the air on its second
        /// press: legs flung back, arms out ahead.
        /// </summary>
        void SkillPose(ref Quaternion armL, ref Quaternion armR, ref Quaternion chest, ref Quaternion head,
                       ref Quaternion thighL, ref Quaternion thighR, ref Quaternion footL, ref Quaternion footR)
        {
            if (PawnRushSkills == null || State != PawnState.Active) return;
            if (bindLeft > 0f)
            {
                // Tied up (R138): the arms bound tight to its sides, the legs together, wriggling against the rope.
                float t = Time.time;
                float w = Mathf.Sin(t * 11f), w2 = Mathf.Sin(t * 7.3f + 1.1f);
                armL = Quaternion.Euler(0f, 4f * w2, 74f + 4f * w);
                armR = Quaternion.Euler(0f, -4f * w2, -74f + 4f * w);
                chest = Quaternion.Euler(3f * w2, 9f * w, 7f * w2);
                head = Quaternion.Euler(-6f + 4f * w, -10f * w, -6f * w2);
                thighL = Quaternion.Euler(2f * w, 0f, 3f);
                thighR = Quaternion.Euler(-2f * w, 0f, -3f);
                footL = footR = Quaternion.identity;
                return;
            }
            if (PrayerPose(ref armL, ref armR, ref chest, ref head, ref thighL, ref thighR, ref footL, ref footR)) return;   // R1251
            // R965 (the user: "앙파상 스킬 모션 … 너무 크고 정신없어. 오른팔 쪽에서 가로축을 기준으로 회전하는 느낌으로"): the pawn's
            // rope out (앙파상-밧줄, held or swinging) - the right arm low at its side, a little out and forward, the hand turning
            // small circles with the rope (the knot goes round it: PawnRushSkillFx.SetFourJY.cs). The rest of the body runs on.
            if (JyRopeOut)
            {
                float turn = Time.time * 12f;
                armR = Quaternion.Euler(0f, -22f + 6f * Mathf.Sin(turn), -56f + 6f * Mathf.Cos(turn));
                return;
            }
            // 10-26: the bishop on its rope (RagdollPawn.BishopLasso.cs).
            if (CordOn && CordPose(ref armL, ref armR, ref chest, ref head, ref thighL, ref thighR, ref footL, ref footR)) return;
            if (!CordOn && LassoPose(ref armL, ref armR, ref chest, ref head, ref thighL, ref thighR, ref footL, ref footR)) return;
            if (HillPose(ref chest, ref head)) return;   // Queen of the Hill's six (a lean only)
            if (skillPiece == PieceKind.Knight && skillStage == SkillStage.Windup)
            {
                // R138 (승규 님: "좀 더 나이트다! 라는 연출"): it rears up like a horse before it springs: leaning back, head up,
                // the arms (its front legs) up in front pawing the air, then drops into the crouch.
                float w = Mathf.Max(0.05f, PawnRushSkills.knightWindup);
                float rear = Mathf.Clamp01(stageTime / (w * 0.6f)), gather = Mathf.Clamp01((stageTime - w * 0.6f) / (w * 0.4f));
                float r = rear * rear * (3f - 2f * rear), paw = Mathf.Sin(stageTime * 40f);
                chest = Quaternion.Slerp(Quaternion.Slerp(chest, Quaternion.Euler(-30f, 0f, 0f), r), Quaternion.Euler(24f, 0f, 0f), gather);
                head = Quaternion.Slerp(Quaternion.Slerp(head, Quaternion.Euler(-24f, 0f, 0f), r), Quaternion.Euler(-10f, 0f, 0f), gather);
                armR = Quaternion.Slerp(Quaternion.Slerp(armR, Quaternion.Euler(0f, -80f, 40f + 28f * paw), r), Quaternion.Euler(0f, 50f, -30f), gather);
                armL = Quaternion.Slerp(Quaternion.Slerp(armL, Quaternion.Euler(0f, 80f, -(40f - 28f * paw)), r), Quaternion.Euler(0f, -50f, 30f), gather);
                thighL = Quaternion.Slerp(Quaternion.Euler(-8f * r, 0f, -4f), Quaternion.Euler(-22f, 0f, -6f), gather);
                thighR = Quaternion.Slerp(Quaternion.Euler(-8f * r, 0f, 4f), Quaternion.Euler(-22f, 0f, 6f), gather);
                footL = footR = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(22f, 0f, 0f), gather);
                return;
            }
            if (skillPiece == PieceKind.Knight && skillStage == SkillStage.Active && !OnFloor)
            {
                // R138: a jumping horse. Going up the front legs fold under the chest and it looks up; over the top it
                // stretches out level; coming down the front legs reach for the ground and it looks at where it lands.
                float vy = bodies[0].linearVelocity.y;
                float up = Mathf.Clamp01(vy / 3f), down = Mathf.Clamp01(-vy / 3f);
                chest = Quaternion.Slerp(Quaternion.Slerp(Quaternion.Euler(14f, 0f, 0f), Quaternion.Euler(-14f, 0f, 0f), up), Quaternion.Euler(28f, 0f, 0f), down);
                head = Quaternion.Slerp(Quaternion.Slerp(Quaternion.Euler(-6f, 0f, 0f), Quaternion.Euler(-22f, 0f, 0f), up), Quaternion.Euler(14f, 0f, 0f), down);
                armR = Quaternion.Slerp(Quaternion.Slerp(Quaternion.Euler(0f, -70f, -48f), Quaternion.Euler(0f, -85f, -4f), up), Quaternion.Euler(0f, -84f, -38f), down);
                armL = Quaternion.Slerp(Quaternion.Slerp(Quaternion.Euler(0f, 70f, 48f), Quaternion.Euler(0f, 85f, 4f), up), Quaternion.Euler(0f, 84f, 38f), down);
                thighL = Quaternion.Slerp(Quaternion.Slerp(Quaternion.Euler(-6f, 0f, -4f), Quaternion.Euler(22f, 0f, -4f), up), Quaternion.Euler(-20f, 0f, -5f), down);
                thighR = Quaternion.Slerp(Quaternion.Slerp(Quaternion.Euler(-6f, 0f, 4f), Quaternion.Euler(22f, 0f, 4f), up), Quaternion.Euler(-20f, 0f, 5f), down);
                footL = footR = Quaternion.Euler(16f, 0f, 0f);
                return;
            }
            if (chainCarry && chainCarryAlly)
            {
                // R153 (plan §5.4): riding the rook's chain like a water ski handle: both arms out ahead holding it, the
                // body leaning back, the legs trailing.
                armL = Quaternion.Euler(0f, 84f, -8f);
                armR = Quaternion.Euler(0f, -84f, 8f);
                chest = Quaternion.Euler(-16f, 0f, 0f);
                head = Quaternion.Euler(-8f, 0f, 0f);
                thighL = Quaternion.Euler(-26f, 0f, -4f);
                thighR = Quaternion.Euler(-34f, 0f, 4f);
                footL = footR = Quaternion.Euler(24f, 0f, 0f);
                return;
            }
            if (chainCarry)
            {
                // An enemy dragged in: pulled off its feet chest first, arms trailing back, legs dangling.
                armL = Quaternion.Euler(0f, -60f, 30f);
                armR = Quaternion.Euler(0f, 60f, -30f);
                chest = Quaternion.Euler(18f, 0f, 0f);
                head = Quaternion.Euler(-14f, 0f, 0f);
                thighL = Quaternion.Euler(-18f, 0f, -6f);
                thighR = Quaternion.Euler(-10f, 0f, 6f);
                footL = footR = Quaternion.Euler(14f, 0f, 0f);
                return;
            }
            if (skillPiece == PieceKind.Rook && (aimLocked || chainPhase != ChainPhase.None) && skillStage != SkillStage.None)
            {
                // R153: the throw: the right arm swung out along the chain's line, the left braced back, leaning back
                // against the pull while it hauls in.
                bool hauling = chainPhase == ChainPhase.Pull || chainPhase == ChainPhase.Rewind;
                armR = Quaternion.Euler(0f, -88f, hauling ? 6f : -4f);
                armL = Quaternion.Euler(0f, 30f, 40f);
                chest = Quaternion.Euler(hauling ? -14f : 6f, hauling ? 0f : -10f, 0f);
                head = Quaternion.Euler(hauling ? 4f : -6f, 0f, 0f);
                thighL = Quaternion.Euler(hauling ? -12f : 0f, 0f, -6f);
                thighR = Quaternion.Euler(hauling ? 10f : 0f, 0f, 6f);
                return;
            }
        }

        LineRenderer Mark(ref LineRenderer mark, string label)
        {
            if (mark == null) mark = SkillMarks.Line(transform, $"{name} {label}");
            return mark;
        }

        MeshRenderer Disc(ref MeshRenderer disc, string label)
        {
            if (disc == null) disc = SkillMarks.Disc(transform, $"{name} {label}");
            return disc;
        }

        void HideSkillMarks()
        {
            SkillMarks.Hide(markA);
            SkillMarks.Hide(markB);
            SkillMarks.Hide(markC);
            SkillMarks.Hide(markD);
            SkillMarks.Hide(markE);
            foreach (var peg in markPegs) SkillMarks.Hide(peg);
            SkillMarks.Hide(markLanding);
            SkillMarks.Hide(markLandingInner);
        }
    }
}
