using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using ObstacleActor = ChessFight.ProtectKing.ImportedObstacleActor;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.PawnRush.Editor
{
    // R725, rebuilt for R928: the Royal Vault (Late_3-3_RoyalVault, a draft for the late obstacle slot) as spec v6 builds it -
    // one way through (Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_SPEC_v6.md, spec v5 where v6 is silent) - crossed by twelve test
    // bots in Play Mode. The lifecycle, the scene, the bodies, the unstick jump, the watches and the records are R725's (the
    // carriage yard's harness, CarriageYardBotTest); the way and every decision are worked out in the section frame
    // (section.transform.InverseTransformPoint) from RoyalVaultRules alone - the beats are its table (RoyalVaultBuilder.Beats
    // builds the section's from it; R.BeatName keys every report line), the floors its tiers - but for the two devices whose
    // state is no function of the clock: the great scales (the bots read their roll and pitch live from the scene's VaultScales
    // and put them through the Rules, ScalePanTop and ScaleStep) and R958's coin-field guards (each guard's round read live from
    // VaultGuards.State, its hits from VaultGuards.Struck, its shot through the Rules' GuardFireAt and GuardShotLine). The bots
    // never retype a device number. The vault is instantiated alone at the origin under an inactive holder and configured as
    // slot 5 before it wakes (option A), and twelve real ragdoll pawns with the Pawn Rush movement and skills cross it:
    //   Run     blind and never sprinting: walks into every device as it comes - it still hops the coins (the pistons' tops as
    //           they stand, the gems as they swing), the bridge's gaps and the scales' (the next pan as it stands) and climbs
    //           the face at the nearest file at once (it could not cross them without); on the roof it walks its line; R958: it
    //           never minds the coin field's guards
    //   Sprint  sprints, and times each device with the sprint's speed and small margins; lunges up the face
    //   Jumper  a careful sprinter: times each device at the run's speed (its stamina may be out) with wide margins - and runs
    //           where it times (the coins, the roof, the ramp, the round door) - waits for a free coin top and changes lane on
    //           the rest, waits at the face's foot for a file whose climb meets no punch and for its stamina. R929: at the bridge
    //           and the scales both careful bots time and cross at the sprint while their stamina holds (the coins' rims outrun
    //           a run), the Jumper with its wide margins
    // One way: spec v6 1's beats A..M in order with the checkpoints CP0..CP7 (Route). Each policy's four bots run every probe;
    // a probe runs one stretch from its own checkpoint to its own finish line (ParseArgs, Through). A fall goes back, after the
    // kill volume's delay, to the highest checkpoint the bot reached, as the playtest does, and on from there (Resume); every
    // hit (YardKit.HitGiven, the climb drawers' VaultDrawerPunch too, and RollingSpawner.Hit for the ramp's rolls), wait, fall,
    // climb and anomaly - stuck, flung, pinned (also in the round door's disc), unrecovered - is counted per beat, a fall at the
    // beat of the column the bot stood in (DropBeat), and a device's report lines count only the crossings that met it (Met).
    // Not people and not online: the bots never shove or grab one another and never look at a cue; they ask the rules the
    // cues show. Where they would crowd they take places (Claim), a table each: the bridge's front at J1's north edge and its
    // rest cell, the roof's joints, the scales' lips and pans, the round door.
    //
    // The controllers (spec v6 7), each a step of the way:
    //   coins    (B, Towers) two lanes x -+TowerLaneX, top to top; before a hop off or onto a piston row or over a gem's gap the
    //            Sprint and the Jumper hold within HopDecide of the edge until RoyalVaultRules.CoinHopGoes - the pistons' tops
    //            and the three gems - holds for their take-off, their margin either side. R958: six guards on the side walls'
    //            ledges follow the pawns in their bands (rows 1-2, 3-4, 5-6 of their own lane), lock a red laser on a chest and
    //            shoot down the locked line; under a locked laser (or a shot due within DodgeLead s) on or near its chest a
    //            careful bot steps DodgeStep across the shot's line toward its top's middle and holds there until the shot is
    //            past, or goes on at once - the hop it waits for, if that goes now by the Rules - when that takes it off the line
    //            in time (GuardDodge); the Run walks on blind
    //   bridge   (D, Hammer: hammer 1's step and hammer 2's) a hop over each of the bridge's four gaps; on a turning coin every
    //            bot's move is set against the coin's carry at the clock (AgainstCarry), so it goes, or holds its spot, over the
    //            ground. R929 (the coins turn fast in hashed slots of a spin and a stop, either way; the hammers at 76 deg/s): the
    //            careful bots keep a lane and wait where the carry is least - at J1's north edge, on each coin's middle - and hop
    //            a gap only while the coins either side stay calm through the hop (BridgeSeamCalmFor, BridgeCoinCalmFor, a
    //            margin either side); a seam lies in a hammer's zone, so it goes only with the body's pass under the head inside
    //            one clear window and a margin (HammerSinceClear, HammerClearFor), the way timed over the turning coins; after
    //            BridgeStallBreak s at one place they take the Rules' careful model's rule; the Run walks through
    //   climb    (E, ClimbFace) R929: 7 rows x 5 files of drawers, each punching once in its own hashed 20 s slots; two feet a
    //            file, a queue on the landing's ends: the Run takes hold at once on the nearest, the others on the file whose
    //            climb at their speed meets no punch soonest (ClimbPathClear, their margin either side), waiting at its foot
    //   roof     (F, Cell) cell by cell: the careful bots wait in the railed joints and cross a drawer's cell while its sweep
    //            stays off their line (DrawerSafeToCross), a jet's while it stays calm (WindSafeToCross), a margin either side
    //            and a place in the next joint theirs; the Run walks its line blind
    //   drop     (G, Drop) off the walk's open north edge onto the terrace, 2 m down
    //   scales   (H, Scales) a column - its lip on the terrace, its south pan, its north pan, the mint landing's lip - single
    //            file on its line, every hop a jump and a dive (R928, the user's 3.3 m "점프+슬라이딩" gaps: Shove, the left
    //            click, pressed in the air): the careful bots go only when a jump and a dive carries onto the live tops (where
    //            they will be at the take-off and as the body comes down) with a margin of rise, diving as late as still carries
    //            (DiveDelay: a dive too soon slides on off a pan's far side), and wait otherwise; the Run hops as it comes and
    //            dives DiveAfter on. The scalesjump probe jumps without diving: a jump alone must never come down on a pan
    //   ramp, round door, board   (J-L: Ramp, VaultDoor, Board) as R927 built them, at their new places
    //
    // The climb (spec v3 D2-D3; R725 had none): Grab held and the move into the face, through the same CharacterCommand as
    // every other step. The pawn's own climb (RagdollPawn.UpdateClimb) takes hold when its chest rays find the face, climbs at
    // its climbSpeed times the piece's Climb, tops out onto the roof's apron by its scripted path, and lets go when a drawer
    // punches it (VaultDrawerPunch, through IHitReceiver) or its stamina runs dry. This editor assembly does not reference
    // RagdollLab, so the bots read the pawn's Climbing, ToppingOut, Lunging and ClimbLunges and its lunge numbers
    // (RagdollParams) by reflection (FindClimbReader), and its stamina through IMiniGamePawn. climbs.csv has one row per latch:
    // the file, its lamp and how long a clear start stayed clear then, the stamina, the outcome (top, punched, dry, topout
    // failed, lost the face, let go, fell), the seconds, the height, the lunges and (R929) the row a punch came from, the
    // stamina at the top and whether the punched body was floored where it came down.
    //
    // Batch (on a copy of the project, so the user's Editor can keep the original open; never -quit, it exits after Play
    // Mode; with a graphics device for the pictures):
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalVaultBotTest.RunPlayBatch
    //         [-vaultBotRuns 4] [-vaultBotSeed 7] [-vaultBotBeat coins|bridge|climb|roof|scales|finale|full]
    //         [-vaultBotPieces pawn|mix] [-vaultBotNoCapture] -logFile <file>
    // (Tools/Run-RoyalVault.ps1 -What Bots does all of it.) Results in Logs/RoyalVaultBots: report.txt (read it - the exit code
    // is 1 only for Play errors and harness failures), crossings.csv, beats.csv, climbs.csv, hits.csv, trace.csv and the
    // pictures.
    [InitializeOnLoad]
    public static class RoyalVaultBotTest
    {
        const string ActiveKey = "ChessFight.R725.VaultBots.Play";
        const string ExitKey = "ChessFight.R725.VaultBots.Exit";
        const string CodeKey = "ChessFight.R725.VaultBots.Code";
        const string Folder = "Logs/RoyalVaultBots";
        const string Report = "report.txt", CrossingsFile = "crossings.csv", BeatsFile = "beats.csv", ClimbsFile = "climbs.csv",
                     HitsFile = "hits.csv", TraceFile = "trace.csv";
        // R928: crossings.csv - who, its coin lane, the outcome and the watches first, then each device in the order the way
        // meets it: the coins with their pistons and the three gems; the bridge's hammers, rest cell and hops; the climb; the
        // roof's drawers, jets and drop; the scales; the ramp; the round door; the board. Per-beat sums are beats.csv's, every
        // latch on the climb face is a climbs.csv row. R929: the bridge's waits for its coins' turns (coin_turn_wait, apart from
        // the hammers'), its stall breaks; the climb's stamina at the top and the knockdowns a punch gave where it dropped the body.
        // R958 (at the end): the coin field's guards - the rounds that followed the bot, the shots fired at it, their hits, the
        // falls into the pit within GuardFallWindow s of a hit, its dodges (tried, worked: that shot missed it, and of the tried
        // those that were the hop on), the seconds it held aside off a shot's line and the seconds down after a hit.
        const string CrossingsHeader =
            "run,seed,bot,policy,piece,lane,finished,seconds,downs,staggers,falls,respawns,unrecovered_falls,lost_s," +
            "stuck,flung,pinned,blind_gaveup,probe,max_speed,max_rise,alone_s," +
            "coin_falls,piston_falls,coin_wait,gem_wait,gem_downs,ruby_downs,emerald_downs,diamond_downs," +
            "hammer1_wait,hammer2_wait,coin_turn_wait,hammer_downs,hammer_double,cell_stop,bridge_hops,bridge_falls,bridge_breaks," +
            "climb_wait,climb_tries,climb_s,punches,climb_stamina,top_stamina,lunges,topout_fails,latch_misses,punch_downs," +
            "drawer_wait,wind_wait,drop_wait,drawer_downs,wind_blowoffs,roof_falls," +
            "scale_column,scale_wait,scale_stall_s,scale_hops,scale_falls," +
            "ramp_downs,ramp_staggers,ramp_jumps," +
            "round_door_wait,round_door_shoves,round_door_pins,board_wait,board_falls,board_sidesteps,tile_let_throughs," +
            "guard_tracked,guard_shots,guard_hits,guard_falls,guard_dodges,guard_dodged,guard_dodge_hops,guard_wait,guard_down_s";
        // R958 (at the end): the guards' hits in the stay and the seconds down after them.
        const string BeatsHeader = "run,bot,beat,t_in,t_out,downs,falls,waits,probe,policy,piece,hits,lost_s,guard_hits,guard_down_s";
        // R929: clear_for_s - how long a clear start on the file stayed clear at the latch (ClimbClearFor at the piece's climb, no
        // margin; 0 latched into a punch); safe - that climb met no punch (ClimbPathClear, no margin); punch_row - the row (0 at
        // the foot) whose drawer punched the climb, -1 none; landing_down - the punched body floored where it came down.
        const string ClimbsHeader = "probe,run,bot,policy,piece,try,file,t,lamp,clear_for_s,safe,stamina,outcome,seconds,height_m,lunges,x," +
                                    "punch_row,top_stamina,landing_down";
        const string HitsHeader = "probe,run,bot,policy,t,kind,knockdown_s,push,x,y,z,piece,beat,back_m";
        const string TraceHeader = "probe,bot,policy,t,x,y,z,vx,vy,vz,tilt,ground,on_feet,move_x,move_z,jump,waiting,run,piece,beat,step," +
                                   "event,top_from,top_to,edge_m,length_m,grab,climbing,stamina";
        const string SectionPath = "Assets/Prefabs/PawnRushSections/Late_3-3_RoyalVault.prefab";
        const string PawnPath = "Assets/Prefabs/RagdollPawn.prefab";
        const int BotCount = 12, Slot = 4, TeamSize = 6;
        // Seconds: the whole test (ten full runs, the physics slower than real time); a full crossing (spec v6 7: 95 % through
        // within 300 s); a one-beat probe (its falls fit); the finale probe (R928: the ramp, the round door - twelve bots queue
        // there, single file - and the board); the trace's step; the settle before a run.
        const float RuntimeLimit = 4800f, FullLimit = 300f, BeatLimit = 90f, TailLimit = 180f, TraceStep = .2f, SettleSeconds = 1f;

        // ------------------------------------------------------------------ the bots' rules (harness policy; device numbers are RoyalVaultRules')

        // A bot standing still at a wait line takes about this long to come up to speed: the time models add it to a start from
        // standing (Standing).
        const double Startup = .25;
        // A jump goes within TakeoffEdge of the edge (the coins', R928 the bridge's gaps and the scales' too); the Jumper waits
        // while another stands TopTaken near the next coin top's middle; a hop has come down once the hips are Touchdown near
        // their ground (a pawn stands them 0.26 m up).
        const float TakeoffEdge = .2f, TopTaken = 1.3f, Touchdown = .45f;
        // The coin pistons and the gems (R928, spec v6 2): the Sprint and the Jumper decide a hop off or onto a piston row, or
        // over a gem's gap (Timed), once they stand within HopDecide of the edge (or land nearer): they set off only when the
        // pistons let the hop land (TowerHopOk) at their take-off and HopMargin either side of it, and when CoinHopGoes - the
        // landing and the gem's swing - holds from the moment the hips pass the edge, HopMargin either side (HopHeld); else they
        // hold where they stand. Once on their way they jump (a bot stopping at the edge slid off it, R725). The Run hops blind.
        const float HopDecide = 1.2f;
        static double HopMargin(Policy rule) => rule == Policy.Jumper ? .25 : .1;
        // R958: the coin field's guards (RoyalVaultRules.Guards, VaultGuards). A careful bot on the coins (the Sprint, the
        // Jumper, a Run that gave up there) dodges a shot coming - a guard's laser locked (Lock), or its shot due within
        // DodgeLead s, its gun's point within DodgeNear of the bot's chest (GuardAimLift over where the guards see it): it goes
        // on at once - the hop it waits for if that goes now by the Rules (CoinHopGoes, DodgeHopMargin either side: under fire it
        // takes no margin of its own), or its way on - when that carries the body DodgeStep off the shot's line by the time the
        // shot reaches it; else it steps across the line on the floor to DodgeStep off it - toward its top's middle, or on the
        // side it already stands if it is DodgeKeepSide off - keeping DodgeRoom inside its top, and holds there (DodgeThere of
        // the spot: a "guard" wait) until the shot is DodgeBeyond past it. Tried, a dodge worked when that shot did not hit it. A
        // round follows the bot whose chest the gun is on within GuardTargetReach; a fall within GuardFallWindow s of a guard's
        // hit is the hit's. The startup note: from standing, a step at the run's pace takes the body GuardHitReach + DodgeClear
        // off the line (the arms past BodyHalf) before the shot is there.
        const double DodgeLead = .5, DodgeBeyond = 1.5, DodgeClear = .05, DodgeHopMargin = 0;
        const float DodgeNear = 1f, DodgeStep = 1.2f, DodgeKeepSide = .35f, DodgeRoom = .5f, DodgeThere = .25f, GuardTargetReach = .75f,
                    GuardFallWindow = 3f;
        const string GuardWait = "guard";
        // The bridge (R928, spec v6 3; R929). A bot on a coin cancels its carry across the way and goes on at what is left
        // (Drive's AgainstCarry, BridgeWalk), the carry the coin's turn at the clock (BridgeCoinCarryX/Z at t). R929 (the coins
        // turn fast - rims 2.83, 3.77 and 4.71 m/s at their cruise, faster than a run - in shared slots of one spin and one stop,
        // each its own way, so no side of the middle line carries less): BridgeLanes lanes BridgePitch apart about the coins'
        // middle line, each with a place where the carry is least - at J1's north edge (front: the hips BridgeWaitBack short of
        // it; more bots queue on J1's ends, J1QueueSpot) and on each coin's middle (coin 2's in the rest cell between the zones):
        // there a coin carries a body at its cruise x 0.8 m at most. The Run's lines are the lanes', by its number; on all of
        // them a seam's widest is 0.44 m, well within a level hop. A careful bot on its way that finds it no longer goes, even at
        // no margin, short of a zone (ZoneLineBack) or of the landing's edge (EdgeLineBack), turns back to its lane's place.
        const int BridgeLanes = 3;
        const float BridgePitch = .8f, BridgeWaitBack = .6f, ZoneLineBack = .6f, EdgeLineBack = 1f;
        // R929: the careful bots' bridge (spec v6 3 as R929 changed it). Both time and cross it at the sprint while their stamina
        // holds BridgeSprintStamina of the bar, at the run's otherwise (at a run the zones' crossings over a turning coin seldom
        // fit a hammer's clear window: the harness probe of 11-29). A hop over a gap - J1's edge, a seam, the landing's edge -
        // goes while the coins either side keep their rims at most BridgeCalmRim from the body's front at the near edge for
        // BridgeHopLong at the pace (BridgeSeamCalmFor at a seam, BridgeCoinCalmFor at an edge), CalmMargin either side. A seam
        // lies in a hammer's zone, so its hop goes with the zone: the body's pass under the head (HammerPassLong about the axle)
        // inside one clear window, HammerMargin either side - the way timed over the turning coins at the moments the body is
        // there, and never over a coin that would carry it sideways faster than its top speed (it could not hold its line).
        // After BridgeStallBreak s waiting at one place a careful bot takes the Rules' careful model's rule (CarefulRunSeconds:
        // no margins, only the coin it lands on calm) - a stall break, counted (bridge_breaks).
        const float BridgeSprintStamina = .6f, BridgeStallBreak = 15f;
        static double HammerMargin(Policy rule) => rule == Policy.Jumper ? .2 : .1;
        static double CalmMargin(Policy rule) => rule == Policy.Jumper ? .1 : .05;
        // The wait kind of a careful bot held by its coins' turns (apart from the hammers' "hammer1" and "hammer2").
        const string CoinTurn = "coin turn";
        // The climb (V13): ten feet, two a file FootPair apart about its middle - an outer file's pair moved in until its outer
        // foot stands FootInset inside the face's side (R928: five files on x -5..5, the landing railed beside the face) - the
        // hips FootBack off the face's front (the pawn's chest rays reach 0.53 m: a step in and it takes hold, LatchLag later);
        // queued on the landing's ends (QueueSpot) while all ten are taken; a foot is free again once its climber's hips are over
        // ClimbFreeY (R929: the face's middle - every row punches now) or it is off the face. R929 (7 rows x 5 files of drawers,
        // each punching once in its own hashed 20 s slots): Jumper and Sprint take hold on the file whose climb from a latch
        // LatchLag later meets no punch soonest - ClimbPathClear at their piece's climb, LatchMargin either side of every out
        // stroke; the Sprint, which lunges, counts each row from its lunging climb's way in to its plain climb's way out
        // (ClimbSpanClear) - with the stamina for the climb and StaminaSpare s of the bar more (cut so the need stays under
        // StaminaFull of the bar: the rook climbs on 83 %); the Run takes hold at once on the nearest file. A latch that never
        // takes within LatchTimeout (the climb's cooldown after a let-go, a body in the way) is tried again from the foot. On the
        // wall: Grab held and the move into the face, which the wall reads as up; the Sprint also lunges whenever its stamina
        // covers the lunge and the rest of the climb with LungeSpare s to spare and the lip is more than half a lunge away (the
        // chest, ClimbChest over the hips, meets the lip first). Off the wall short of the roof is judged once the bot stands
        // again, or after OffWallJudge s (PunchLanding s after a punch, which may drop it from up to 5.6 m: a knockdown in that
        // time is the punch's landing, counted): a climb whose hips came TopReach under the face's top, or that was on the
        // scripted path onto it, is a failed top-out.
        const float FootBack = .7f, FootPair = .8f, FootInset = .5f, LatchTimeout = 1.2f, TopReach = .7f, ClimbChest = .2f, OffWallJudge = 1.5f,
                    PunchLanding = 4f;
        static float ClimbFreeY => Fl(R.FaceFoot + (R.FaceTop - R.FaceFoot) / 2);
        const double LatchLag = .2, LungeSpare = .5, StaminaFull = .97;
        static double LatchMargin(Policy rule) => rule == Policy.Sprint ? .15 : .35;
        static double StaminaSpare(Policy rule) => rule == Policy.Sprint ? .8 : 1.5;
        // The roof's gauntlet (R928, spec v6 4): JointPlaces places in each railed joint, the hips on its middle line - before a
        // jet's cell on the jet's side, the first JetHug off its wall (a body within 0.88 m of it is not carried off the walk in
        // one blow) and the others JetPitch on across; elsewhere the walk's middle first, then JointPitch either side (the Run's
        // lines too, by its number); the first joint's queue on the apron (ApronQueueSpot). The margins either side of a cell's
        // crossing (CellGoes).
        const int Joints = R.RoofCellCount + 1, JointPlaces = 3;
        const float JointPitch = 1.4f, JetHug = .6f, JetPitch = 1.2f;
        static double RoofMargin(Policy rule) => rule == Policy.Jumper ? .2 : .1;
        // A drawer's knockdown carries the body off the walk's open edge into the pit. Until it is on its feet again, and at most
        // DrawerCarry s, what the carry does to it is reported besides (CarryWatch); the watches judge it as everywhere else.
        // R928: a fall in the roof's beat within WindFall s of the hips in a blowing jet's box, and not swept by a drawer since,
        // is a wind blow-off.
        const float DrawerCarry = 5f, WindFall = 4f;
        // The drop (R928): a careful bot walks off its last joint only while no other bot stands on the terrace within
        // DropClear of where it comes down (DropOn past the walk's edge).
        const float DropClear = 1.2f, DropOn = .9f;
        // The great scales (R928, spec v6 5). Where a bot waits to hop: RunUp short of the edge it goes off (a hop from a standing
        // start right at an edge carries too little; a run-up of 0.8 m is the run's top speed and more). A column's places are
        // single file on its line, ScaleFile apart, ScaleSlots of them on each of its floors - at its lip on the terrace, on its
        // south pan, on its north pan (more bots queue behind the lip, ScaleQueueSpot) - and the bot on a floor's first place
        // decides. A careful hop wants ScaleHopOk with RiseMargin of rise to spare; a careful bot that has stood at a first place
        // ScaleStallBreak s without going drops that margin and, with the stamina, times the hop at its sprint (no stall for ever
        // under a crowd's weight, spec v6 7). The startup check simulates the scales ScaleSettle s from level, then two of their
        // sways' common periods (ScaleSwayCommon: 7 and 5.5 s).
        // R928: RunUp 1.5 m (was 0.8): the 3.3 m dive gaps want the sprint's speed at the take-off.
        const float RunUp = 1.5f, ScaleFile = 1f, ScaleStallBreak = 6f;
        // R928: a dive's chest must come down DiveSpare past the far edge, and no careful bot dives later than DiveLatest after
        // its take-off (the jump has come down by about 0.69 s).
        const double DiveSpare = .3, DiveLatest = .5;
        const int ScaleSlots = 2;
        const double ScaleSettle = 10, ScaleSwayCommon = 77;
        static double RiseMargin(Policy rule) => rule == Policy.Jumper ? .1 : .05;
        // The round door (V10'): DoorPlaces places fanned out in front of it (DoorFan, the first on its middle line DoorPlaceBack
        // short of the wall), a bot moving up as one frees; from the first one through the doorway on its middle line once the
        // bot ahead is DoorFollow on - the Run whenever the door is passable, the others when it stays passable (DoorPassableFor)
        // from DoorMargin before the body's way in (RoundDoorIn) to DoorMargin after its way out (RoundDoorOut) and they step in
        // before the closing warning (RoundDoorGoes); shoved back out or shut out, they decide again.
        const int DoorPlaces = 12;
        const float DoorPlaceBack = 1f, DoorFollow = 1.2f;
        static double DoorMargin(Policy rule) => rule == Policy.Jumper ? .3 : .1;
        // The board (V20): out of the doorway onto rank 1 at the bot's file (StartFile: files 2..7, never x 0, the 2 cm seam
        // between d and e), then square to square. The Run walks up its file blind. The others make for the square ahead when
        // it stays shut (BoardShutFor) from their way there until BoardDwell s after, else for a square beside them from which
        // the one ahead does, else hold their own while it is not warned (BoardTileWarn) and stays shut BoardLeave s more (the
        // time to step off it sideways from its middle, and 0.3 s for the Jumper, 0.15 s for the Sprint); short of that they step
        // onto the neighbour that stays shut the longest past their way there (a sidestep). A square they make for is kept while
        // it still stays shut their way there and half BoardDwell more.
        static double BoardDwell(Policy rule) => rule == Policy.Jumper ? 1.5 : 1.0;
        static double BoardLeave(Policy rule, double v) => Startup + (R.BoardSquare / 2 + R.BodyHalf) / v + (rule == Policy.Jumper ? .3 : .15);
        // The ramp's rolls (V15): the Run walks its roll lane's middle line, blind (a coin knocks it down, a bar staggers it). The
        // others take the lane whose bars they would meet the fewer of on the way up (PickRollLane: the schedule's query,
        // Rolls), walk the line RollAside off its middle toward the ramp's middle and jump each of its bars at the middle of the
        // presses that keep the feet over it while it passes the body (RollJump; up the slope none does). The coins' "step
        // aside" (v5 3.5), inside the lane: a coin is a disc to RollingSpawner, striking only bodies within RollBigThick / 2 +
        // RollStrikeReach of its mid-plane, so a body whose middle is R.CoinDodge (0.62 m) or more off its lane's line is
        // passed; the line keeps DodgeSpare more for the arms and the bot's drift, and stays out of the other lanes' reach (a
        // bar's is all but 0.1 m of its lane: AssertReachable). A roll's reach is judged RollSpare past RollingSpawner's
        // (R.RollStrikeReach, round a bar's log and a coin's rim).
        const float DodgeSpare = .2f, RollSpare = .03f, LaneAhead = 2.5f;
        static float RollAside => Fl(R.CoinDodge) + DodgeSpare;
        static float RollReach => Fl(R.RollStrikeReach) + RollSpare;
        // Falls: a bot whose hips drop this far under where they were when it last stood is on its way down (no floor of the
        // vault lies that far under the one next to it but the climb's, which only a punch drops a body down, onto the landing,
        // and the roof's walk over the terrace, which the drop ends on). R927 (R-F1): the fall counts at the beat of the column
        // the bot stood in (DropBeat).
        const float DropBelow = 1.5f;

        // The speed a bot times a crossing at in play (Pace): the Sprint the sprint's only while its stamina can carry one (a
        // pawn that ran dry sprints again from RagdollTuning's sprintResume, SprintStamina of the bar), else the run's, which it
        // then moves at - timing a tired sprinter at 3.6 m/s sent it in 30 % late. The Jumper times at the run's and, where it
        // plans ahead (RunsAt), also moves at it: a sprint would take it in early.
        const float SprintStamina = .3f;
        static double Pace(Bot bot, Policy rule) => rule == Policy.Sprint && Stamina(bot) >= SprintStamina ? R.SprintSpeed : R.RunSpeed;
        // The careful model's middle speed (CarefulModel): what Sprint and Jumper average once their stamina is out (R725).
        const double MidSpeed = 3.1;
        // The stamina (seconds of the bar) a bot takes hold with: the climb's own (ClimbStaminaShare) and StaminaSpare more - R929:
        // no more than StaminaFull of the bar, what it fills to while the bot waits (the rook's 5.6 m take 83 % of it); the Run
        // only something to hold on with.
        static double StaminaNeed(Bot bot, Policy rule)
        {
            if (rule == Policy.Run) return .4;
            double climb = R.ClimbStaminaShare(R.FaceTop - R.FaceFoot, bot.ClimbScale) * R.StaminaSeconds;
            return climb + Math.Max(0, Math.Min(StaminaSpare(rule), StaminaFull * R.StaminaSeconds - climb));
        }

        // R929: a bot's climb speed (the pawn's times its piece's Climb), and the Sprint's while it lunges whenever it can - a
        // lunge's lungeHeight in lungeTime, then the plain climb through its cooldown (Lunge) - which reaches a row sooner.
        static double ClimbSpeed(Bot bot) => R.ClimbUpSpeed * bot.ClimbScale;

        static double LungeClimbSpeed(Bot bot)
        {
            if (bot.Policy != Policy.Sprint || lungeTime <= 0f) return ClimbSpeed(bot);
            double rest = lungeCooldown + .05;
            return Math.Max(ClimbSpeed(bot), (lungeHeight + ClimbSpeed(bot) * rest) / (lungeTime + rest));
        }

        // R928: the probes, each one stretch of the one way (and the whole of it, full).
        enum Probe { Coins, Bridge, Climb, Roof, Scales, ScalesJump, Finale, Full }
        enum Policy { Run, Sprint, Jumper }
        // What a bot does at a node of its way: Pass on to it; a device's own step (each steers by its own places and lines: a
        // node's point, where it has one, is only where its step ends).
        enum Step { Pass, Towers, Hammer, Climb, Cell, Drop, Scales, Ramp, VaultDoor, Board }
        // A bot's climb: none yet, at its foot (or queued for one), taking hold (Grab held, into the face), on the wall, on the
        // scripted path onto the top, off the wall short of the roof (on again once it stands on the landing).
        enum ClimbStage { None, Foot, Latch, Wall, Top, Off }

        // A point of a bot's way (section frame) and what it does there; a Pass is reached within Reach metres flat.
        sealed class Node
        {
            public readonly Step Kind;
            public readonly Vector3 At;
            public readonly int Device;
            public readonly float Reach;

            public Node(Step kind, Vector3 at, int device = 0, float reach = 1.5f)
            {
                Kind = kind;
                At = at;
                Device = device;
                Reach = reach;
            }
        }

        // One stay in one beat (beats.csv), or a crossing's sum per beat (In the first entry, Out the last exit). Beat is the
        // Rules' beat index (R.BeatName[Beat] in every report), -1 outside every beat.
        sealed class BeatVisit
        {
            public int Beat = -1;
            public float In, Out = float.NaN, Waits, Lost;
            public int Downs, Falls, Hits;
            // R958: the coin field's guards' hits in it, and the seconds down after them (until up again or in the pit)
            public int GuardHits;
            public float GuardDown;
        }

        // One latch on the climb face and how it ended (climbs.csv, the report's climb lines).
        sealed class ClimbTry
        {
            public int Run, Bot, Try, File, Lunges;
            public Policy Policy;
            public PieceKind Piece;
            public string Outcome;
            public R.Cue Lamp;
            public bool Safe;
            public float At, Seconds, Stamina, Height;
            public double ClearFor;
            // R929: the punched row (0 at the foot; -1 none), the stamina at the top (NaN short of it), floored where it came down
            public int PunchRow = -1;
            public float TopStamina = float.NaN;
            public bool LandingDown;
        }

        // A bot: who it is (kept across runs) and the crossing it is on (Place makes a fresh one for every run).
        sealed class Bot
        {
            public int Index, Team;
            public Policy Policy;
            public PieceKind Piece = PieceKind.Pawn;
            public GameObject Body;
            public ICharacterDriver Driver;
            public IMiniGamePawn Mini;
            public Component Pawn;   // its RagdollPawn, read by reflection (FindClimbReader)
            public Rigidbody Hips;
            public Collider[] Parts = new Collider[0];
            // its piece's climb (ChessPieces' Climb) and the latch rule that climb can meet (ClimbRules)
            public double ClimbScale = 1, LatchMargin;
            public bool LatchSafe = true;

            // the way: its coin lane, its line over a device (the bridge's, a roof cell's), its ramp roll lane (-1 not chosen
            // yet), the scales' column it takes (0 not chosen yet; Route chooses again after a fall) and the floor of the scales it
            // last stood on, its board file (0 not chosen yet) and the square it makes for there (rank 0: none; forced: a
            // sidestep off a square about to open)
            public readonly List<Node> Route = new List<Node>();
            public int Next;
            public bool Going, ToForced;
            public float Lane, Line, LaneSwitchedAt = -99f, GoingAt = -99f;
            public int RollLane = -1, ScaleCol, ScaleFloor = -1, BoardFile, ToFile, ToRank;
            public int TowerNode;
            // R929: the bridge - its lane (-1 none yet), the gap a careful bot set off over (Going) and the z past which that
            // commitment ends (GoingTo), whether it set off at the sprint, since when it has waited at one place (-1 not waiting:
            // BridgeStallBreak), and its stall breaks
            public int BridgeLane = -1, GoingGap = -1, BridgeBreaks;
            public float GoingTo, BridgeHeldSince = -1f;
            public bool GoSprint;
            // a hop (the coins', the bridge's, the scales')
            public bool InAir;
            public Vector3 TakeoffAt;
            public float TakeoffEdge, TakeoffTime = -99f, SettledOn = -99f;
            public int TakeoffFrom, TakeoffTo;
            // R928: the scales' dive (the user's "점프+슬라이딩"): how long after this hop's take-off to press it (DiveDelay, chosen
            // with the hop; -1 none), when (DiveAt, -1 none); the dives pressed and the hops that came down on the next pan
            public double DiveDelay = -1;
            public float DiveAt = -1f;
            public int ScaleDives, ScaleLandings;
            // when a roof drawer last knocked it down while it has not been on its feet since (DrawerCarry; -99 none), and when its
            // hips were last in a blowing jet's box (WindFall)
            public float DrawerDownAt = -99f, BlownAt = -99f;
            // the climb: its foot (climbSlots), its stage, the latch it is on
            public int Foot = -1;
            public ClimbStage Stage;
            public float LatchedAt = -99f, OffWallAt = -99f, LatchY, LatchX, LatchStamina, ClimbPeak, PunchedAt = -99f, LastLunge = -99f;
            public int LatchFile, LatchLunges;
            public R.Cue LatchLamp;
            public double LatchClearFor;
            public bool LatchWasSafe;
            // R929: the last punch's row, when a punch's drop last floored it (PunchLanding), those knockdowns, and the stamina it
            // last stood on the roof with after a climb
            public int PunchRow = -1, PunchDowns;
            public float PunchDownAt = -99f, TopStamina = float.NaN;
            // R958: the coin field's guards - the rounds that followed it, the shots fired at it, their hits (VaultGuards.Struck),
            // the falls into the pit within GuardFallWindow s of a hit, its dodges (tried, worked, of the tried the hops on) and the
            // seconds down after a hit; when the last hit came (-99 none; a fall soon after is its), since when it is down after one
            // (-1 not) and the stay that time counts in
            public int GuardTracked, GuardShots, GuardHits, GuardFalls, GuardDodges, GuardDodged, GuardDodgeHops;
            public float GuardDown, GuardHitAt = -99f, GuardDownAt = -1f;
            public BeatVisit GuardDownVisit;
            // the dodge under way (GuardDodge): its guard (-1 none), the hop on (the coins' own steering) or a step to DodgeTo
            // (section frame), and the clock when its shot is past (GuardWatch ends it there); the last shot dodged (its guard and
            // its moment), never dodged twice
            public int DodgeGuard = -1, DodgedGuard = -1;
            public bool DodgeHop;
            public Vector3 DodgeTo;
            public double DodgePast, DodgedShot = double.NaN;
            // this frame
            public bool Feet, Waiting, Grab;
            public float Ground = float.NaN;
            public string WaitKind;
            // the crossing
            public bool Running, Done;
            public float Started, FinishedAt, LastHit = -99f, LastJump = -99f, CheckTime, PressSince = -1f;
            public Vector3 CheckAt;
            public int Downs, Staggers, Falls, Respawns, Stuck, Flung, Pinned, GaveUpCount, Recovered;
            public int HammerDouble, ClimbTries, Punches, Lunges, TopoutFails, LatchMisses, PistonFalls, RoundDoorPins, TileLetThroughs,
                       RampJumps, BoardSidesteps;
            // R928: hops over the bridge's gaps and from floor to floor of the scales, falls off the roof in a jet's blow, and the
            // longest unbroken wait at a first place of the scales (Stall; StallSince its start, -1 none)
            public int BridgeHops, ScaleHops, WindBlowOffs;
            public float Alone, MaxSpeed, MaxRise, Lost, ScaleStall, StallSince = -1f;
            // seconds waited, by kind (Wait's kind: "coin", "gem", R958 "guard" (held aside off a guard's shot), "hammer1",
            // "hammer2", R929 "coin turn" (the bridge's coins), "climb", "drawer", "wind", "drop", "scales", "round door", "board")
            public readonly Dictionary<string, float> WaitBy = new Dictionary<string, float>();
            // the devices it met (R-F3): a step it went through, waited at, was hit by or fell at
            public readonly HashSet<Step> Met = new HashSet<Step>();
            public float ClimbSeconds = float.NaN, ClimbStamina = float.NaN;
            public bool CellStop;
            public bool DownByHammer0, DownByHammer1;
            public int HammerPassOf = -1, HammerPassHits;
            public readonly Dictionary<string, int> DownsBy = new Dictionary<string, int>(), StaggersBy = new Dictionary<string, int>();
            // every knockdown: its Kind ("gem ruby", "hammer 2", ...) and Time.time
            public readonly List<KeyValuePair<string, float>> DownLog = new List<KeyValuePair<string, float>>();
            public float UpAt = -99f;
            public readonly Dictionary<int, int> FallsAt = new Dictionary<int, int>(), DownsAt = new Dictionary<int, int>();
            public readonly HashSet<int> GaveUp = new HashSet<int>();
            public readonly List<BeatVisit> Visits = new List<BeatVisit>();
            public BeatVisit Visit;
            // Where a fall counts (R927 R-F1): the beat of the column the hips stood in, at their height when the bot last stood
            // (FootY), where they first dropped DropBelow under it (DropBeat: over the pit beside the edge it went off, or over the
            // gap it fell into), else the stay it last stood in (FootVisit) - not the box the hips are falling through when they
            // reach the kill volume (R725), nor the "(none)" under every beat they pass first.
            public BeatVisit FootVisit;
            public int DropBeat = -1;
            public float FootY = float.NaN;
            // falls (OpenFalls: the falls since the bot last made its ground good again, all recovered together)
            public bool FallPending, RespawnQueued, FallOpen;
            public int FallRun, OpenFalls;
            public float RespawnAt, FellAt, SettledAt = -99f, FallProgress, ProgressZ = float.MinValue;
            public BeatVisit FallVisit;
            public CourseCheckpoint Highest;
            public int HighestNumber;
            // watches (the disc: the round door's)
            public bool InFlung, SolidPinned, DiscPinned;
            public float FlungAt, InsideSince = -1f, CarryInsideSince = -1f, DiscInsideSince = -1f;
        }

        // A finished run's crossing, for the report: its knockdowns and staggers by device (Device), its falls by beat, its waits
        // by kind, the devices it met (Met: what a device's report lines count).
        sealed class Crossing
        {
            public int Run, Bot;
            public Policy Policy;
            public PieceKind Piece;
            public string Lane, ScaleColumn;
            public bool Finished, BothHammers, CellStop;
            public float Seconds, ScaleStall;
            public int Downs, Falls, Stuck, Flung, Pinned, Unrecovered, PistonFalls, HammerDouble, ClimbTries, Punches, TopoutFails,
                       LatchMisses, RoundDoorPins, RampJumps, BoardSidesteps, TileLetThroughs, BridgeHops, ScaleHops, WindBlowOffs, ScaleDives,
                       ScaleLandings, BridgeBreaks, PunchDowns;
            // R958: the coin field's guards (Bot's)
            public int GuardTracked, GuardShots, GuardHits, GuardFalls, GuardDodges, GuardDodged, GuardDodgeHops;
            public float GuardDown;
            public float ClimbSeconds, ClimbStamina, TopStamina;
            public Dictionary<string, int> DownsBy, StaggersBy;
            public Dictionary<string, float> WaitBy;
            public Dictionary<int, int> FallsAt;
            public HashSet<Step> Met;
            public List<KeyValuePair<string, float>> DownLog;
            public Dictionary<int, BeatVisit> Beats;

            public int DownsOf(string device) => DownsBy.TryGetValue(device, out int n) ? n : 0;
            // R928: knockdowns of one kind ("gem ruby"; DownsOf counts the device, all the gems).
            public int DownsOfKind(string kind) => DownLog.Count(d => d.Key == kind);
            public int StaggersOf(string device) => StaggersBy.TryGetValue(device, out int n) ? n : 0;
            public int FallsIn(int beat) => FallsAt.TryGetValue(beat, out int n) ? n : 0;
            public float Waited(string kind) => WaitBy.TryGetValue(kind, out float s) ? s : 0f;
        }

        // A hit waiting 1.5 s for how far back it pushed the bot (hits.csv's back_m).
        sealed class PendingHit
        {
            public Bot Bot;
            public float At, Z, MinZ;
            public string Row;
            public bool HammerDown;
        }

        // A roll spawner's rolls as the bots read them (V15, R927): the same RollingSchedule the spawner draws from the section's
        // seed and its salt (RollingSpawner.OnSection; its gaps as the spawner's float fields hold them, so the draws agree to
        // the last bit), and where a roll is - out of its hole at its Time, down the way (-z) at RollSpeed, out of reach once it
        // has sunk through the grate's last metre (RollingSpawner.Duration). One for all the bots: the schedule is written ahead
        // as far as they ask and forgets what has gone (Forget). The floor the rolls ride (the spawner's profile: the ramp's
        // slope), which a hop over a bar must clear too.
        sealed class Rolls
        {
            readonly RollingSchedule schedule;
            readonly double[] laneX, profileZ, profileY;
            public readonly double HoleZ, DrainZ;

            public Rolls(double[] laneX, double holeZ, double drainZ, double[] profileZ, double[] profileY, int salt, RollingSchedule.Rules rules)
            {
                this.laneX = laneX;
                this.profileZ = profileZ;
                this.profileY = profileY;
                HoleZ = holeZ;
                DrainZ = drainZ;
                rules.MinGap = (float)rules.MinGap;
                rules.MaxGap = (float)rules.MaxGap;
                schedule = new RollingSchedule(SeededSchedule.Hash(section.Seed, salt), section.StartClock, rules);
            }

            public int Lanes => laneX.Length;
            public double LaneX(int lane) => laneX[lane];
            // Seconds from leaving the hole to out of reach.
            public double Duration => (HoleZ - (DrainZ - 1)) / R.RollSpeed;
            // The floor's height at z (RollProfile: the spawner's rule).
            public double Floor(double z) => R.RollProfile(profileZ, profileY, z);

            // The rolls of `lane` (every lane for -1) that leave their holes from..until, in order.
            public void Leaving(int lane, double from, double until, List<RollingSchedule.Roll> into)
            {
                into.Clear();
                schedule.Advance(until);
                for (int i = 0; i < schedule.Count; i++)
                {
                    var e = schedule[i];
                    if (e.Time > until) break;
                    if (e.Time >= from && (lane < 0 || e.Lane == lane)) into.Add(e);
                }
            }

            public void Forget(double before) => schedule.Prune(before);
        }

        // R928: the great scales' state as a hop is judged on it (ScaleHopAhead) - their roll and pitch and those speeds, the
        // riders on the four pans, the clock - read live from the scene (LiveScales) or simulated (the startup check).
        struct ScaleState
        {
            public float Roll, RollSpeed, Pitch, PitchSpeed;
            public int SouthWest, SouthEast, NorthWest, NorthEast;
            public double Clock;
        }

        static readonly List<Bot> bots = new List<Bot>();
        static readonly List<Crossing> crossings = new List<Crossing>();
        static readonly List<ClimbTry> climbs = new List<ClimbTry>();
        static readonly List<string> errors = new List<string>(), anomalies = new List<string>();
        static readonly StringBuilder crossingRows = new StringBuilder(), beatRows = new StringBuilder(), climbRows = new StringBuilder(),
                                      hitRows = new StringBuilder(), traceRows = new StringBuilder();
        static readonly Queue<Action> pictures = new Queue<Action>();
        static readonly HashSet<int> pictured = new HashSet<int>();
        static readonly List<PendingHit> pendingHits = new List<PendingHit>();
        static readonly List<KeyValuePair<PieceKind, float>> hammerBacks = new List<KeyValuePair<PieceKind, float>>();
        static readonly List<float> leaders = new List<float>();
        static readonly Dictionary<int, CourseCheckpoint> checkpoints = new Dictionary<int, CourseCheckpoint>();
        // The climb face's ten feet (file x 2 + side) and the bot that has claimed each (ClimbFace).
        static readonly Bot[] climbSlots = new Bot[R.ClimbFiles * 2];
        // R928: the places, a table by device (Claim): the bridge's front at J1's north edge and (R929) its lanes' places on the
        // coins' middles (CoinPlace: coin 2's is the rest cell's), the roof's joints (joint j's from j x JointPlaces), the scales'
        // (ScaleTable: a column's lip and its two pans), the round door's. Place and Play clear them; Route, a fall and the finish
        // release a bot's (ReleasePlaces), a step's end its own (EndStep).
        static readonly Bot[] frontPlaces = new Bot[BridgeLanes], coinPlaces = new Bot[R.BridgeCoinCount * BridgeLanes],
                              jointPlaces = new Bot[Joints * JointPlaces], scalePlaces = new Bot[2 * 3 * ScaleSlots], doorPlaces = new Bot[DoorPlaces];
        static readonly Bot[][] placeTables = { frontPlaces, coinPlaces, jointPlaces, scalePlaces, doorPlaces };
        static readonly RaycastHit[] under = new RaycastHit[16];
        static readonly Collider[] overlaps = new Collider[32];
        static PawnRushSection section;
        static Transform sectionRoot;
        static Camera captureCamera;
        static Collider roundDisc;
        // R928: the great scales (their state read live; null: the bots take the pans as level), the roof's wind jets by jet
        // (their own carried counts, for the report), the ramp's rolls as the bots read them.
        static VaultScales scales;
        static readonly VaultWindJet[] windJets = new VaultWindJet[R.WindPhase.Length];
        static Rolls rampRolls;
        // R958: the coin field's guards (read live; null: the vault has none, the bots never mind them) and each guard's round as
        // GuardWatch last saw it - its phase, the moment that phase began, the bot it follows (null: none seen) - and the shots
        // the bots saw fired.
        static VaultGuards guards;
        static readonly R.GuardPhase[] roundPhase = new R.GuardPhase[R.GuardCount];
        static readonly double[] roundSince = new double[R.GuardCount];
        static readonly Bot[] roundBot = new Bot[R.GuardCount];
        static int guardShotsSeen;
        static Probe probe = Probe.Full;
        static bool mix;
        static int phase, run, runs, seed, seedCp;
        static float limit, runBegan, startAt, lastTick, nextTrace;
        static double beganAt, playRequestedAt, editorIdleAt, runClock;
        static bool stopping;
        // What roof drawers' knockdowns did to the bodies they carried (CarryWatch, over the whole test): reported (the watches
        // judge those bodies too).
        static float carryAcross, carryUp, carryInside;
        static string carryInsideOf;

        static string ProbeName => probe.ToString().ToLowerInvariant();

        static RoyalVaultBotTest()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Vault Bots (Play)", false, 208)]
        public static void RunMenu() => RunPlayBatch();

        public static void RunPlayBatch()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report),
                "Royal Vault bot test (R958, spec v6 with R929's coin bridge and 7-row climb face and R958's coin-field guards): twelve ragdoll pawns cross the Royal Vault (Late_3-3_RoyalVault), one way through, in Play Mode - " +
                "blind runners, sprinters and careful jumpers, their way and timing worked out from RoyalVaultRules (the great scales and the guards read live).\n" +
                "Bot proxies: not people, not online, not verification.\n");
            File.WriteAllText(Path.Combine(Folder, CrossingsFile), CrossingsHeader + "\n");
            File.WriteAllText(Path.Combine(Folder, BeatsFile), BeatsHeader + "\n");
            File.WriteAllText(Path.Combine(Folder, ClimbsFile), ClimbsHeader + "\n");
            File.WriteAllText(Path.Combine(Folder, HitsFile), HitsHeader + "\n");
            File.WriteAllText(Path.Combine(Folder, TraceFile), TraceHeader + "\n");
            // The vault's numbers are code defaults the prefab does not serialize, and Unity bakes a prefab into its imported
            // artifact without importing it again when only code changes (the carriage yard's lesson, R661): imported again here.
            if (File.Exists(SectionPath)) AssetDatabase.ImportAsset(SectionPath, ImportAssetOptions.ForceUpdate);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(CodeKey, 0);
            playRequestedAt = editorIdleAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.update += BeginPlayWhenIdle;
        }

        static void BeginPlayWhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - playRequestedAt > 120f)
            {
                EditorApplication.update -= BeginPlayWhenIdle;
                SessionState.SetBool(ActiveKey, false);
                Log("FAIL: Editor startup did not settle before Play Mode");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { editorIdleAt = now; return; }
            if (now - editorIdleAt < 2f) return;
            EditorApplication.update -= BeginPlayWhenIdle;
            Log("Beginning Play Mode after Editor startup settled");
            EditorApplication.isPlaying = true;
        }

        static int Arg(string name, int fallback)
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out int value) ? value : fallback;
        }

        static string ArgText(string name, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length && !args[at + 1].StartsWith("-") ? args[at + 1] : fallback;
        }

        static bool NoCapture => Array.IndexOf(Environment.GetCommandLineArgs(), "-vaultBotNoCapture") >= 0;

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                phase = 0;
                run = 0;
                bots.Clear(); crossings.Clear(); climbs.Clear(); errors.Clear(); anomalies.Clear(); pictures.Clear(); pictured.Clear();
                pendingHits.Clear(); hammerBacks.Clear(); leaders.Clear(); checkpoints.Clear();
                Array.Clear(climbSlots, 0, climbSlots.Length);
                ClearPlaces();
                crossingRows.Clear(); beatRows.Clear(); climbRows.Clear(); hitRows.Clear(); traceRows.Clear();
                section = null;
                sectionRoot = null;
                roundDisc = null;
                scales = null;
                Array.Clear(windJets, 0, windJets.Length);
                rampRolls = null;
                guards = null;
                Array.Clear(roundBot, 0, roundBot.Length);
                guardShotsSeen = 0;
                nextTrace = lastTick = 0f;
                stopping = false;
                carryAcross = carryUp = carryInside = 0f;
                carryInsideOf = null;
                beganAt = EditorApplication.timeSinceStartup;
                Application.logMessageReceived += OnLog;
                YardKit.HitGiven += OnHit;
                RollingSpawner.Hit += OnRollHit;
                KillVolume.Entered += OnFall;
                Checkpoint.Reached += OnCheckpoint;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) CompleteExit();
        }

        static void OnLog(string condition, string stack, LogType type)
        {
            // The render pipeline's editor package about its own shader on the first capture in batch mode (R516): not the game's.
            if (condition != null && condition.StartsWith("Host type is not matching any asset type") && condition.Contains(".urtshader")) return;
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
                errors.Add(condition + "\n" + stack);
        }

        // ------------------------------------------------------------------ the run

        static void Tick()
        {
            if (!EditorApplication.isPlaying || stopping) return;
            // R516: the Editor's Error Pause stops Play on a render pipeline message that is not the game's.
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            try
            {
                if (EditorApplication.timeSinceStartup - beganAt > RuntimeLimit)
                    throw new InvalidOperationException("the bot test exceeded " + RuntimeLimit + " seconds");
                if (pictures.Count > 0) { pictures.Dequeue()(); return; }
                float now = Time.time, dt = Mathf.Max(0f, now - lastTick);
                lastTick = now;
                switch (phase)
                {
                    case 0:
                        Build();
                        phase = 1;
                        return;
                    case 1:
                        if (now < startAt) return;
                        StartRun(now);
                        phase = 2;
                        return;
                    case 2:
                        Respawns(now);
                        GuardWatch(now);
                        Drive(now);
                        Watch(now, dt);
                        FlushHits(now, false);
                        if (bots.All(b => b.Done) || now - runBegan > limit)
                        {
                            EndRun(now);
                            run++;
                            if (run >= runs) { phase = 3; return; }
                            Place();
                            phase = 1;
                        }
                        return;
                    case 3:
                        Finish();
                        return;
                }
            }
            catch (Exception e)
            {
                Log("FAIL: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                StopPlay(1);
            }
        }

        static void Build()
        {
            ParseArgs();
            Log("Probe " + ProbeName + ": " + runs + " run(s), seed " + seed + ", pieces " + (mix ? "mix" : "pawn") + ", " + S(limit, "0") + " s a run");
            // 1. The ragdoll lab's physics rate, before any body exists (PhysicsProfile: 120 Hz, 24 solver iterations).
            new GameObject("Physics profile (bot test)").AddComponent<PhysicsProfile>();
            // 2. The Pawn Rush movement every pawn of a Pawn Rush scene has, and the piece skills: PawnRushCourseSkills hands
            // them out and attaches itself only in a course scene with a playtest spawner, so it is added here, by name (this
            // editor assembly does not reference RagdollLab).
            CourseSkills.PawnRush = true;
            var skills = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("ChessFight.RagdollLab.PawnRushCourseSkills")).FirstOrDefault(t => t != null);
            if (skills == null) throw new InvalidOperationException("PawnRushCourseSkills not found: the bots would not move as Pawn Rush pawns");
            new GameObject("Pawn Rush skills (bot test)").AddComponent(skills);
            // 3. Sky, sun and the capture camera.
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            DynamicGI.UpdateEnvironment();
            var sun = new GameObject("Bot test sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.2f; sun.color = Color.white; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.sun = sun;
            captureCamera = new GameObject("Bot test camera").AddComponent<Camera>();
            captureCamera.clearFlags = CameraClearFlags.Skybox;
            captureCamera.nearClipPlane = .1f; captureCamera.farClipPlane = 500f;
            captureCamera.gameObject.AddComponent<AudioListener>();
            // 4. What the bodies run with.
            Log("Physics: Time.fixedDeltaTime " + S(Time.fixedDeltaTime, "0.#####") + " s (" + Mathf.RoundToInt(1f / Time.fixedDeltaTime) + " Hz), "
                + "Physics.defaultSolverIterations " + Physics.defaultSolverIterations);
            Log("Pawn Rush movement and skills: " + skills.Name + " added (every pawn gets PawnRushPhysicsParams on its first frame)");
            // 5. The vault alone at the origin, configured as the round configures slot 5 before anything in it wakes.
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SectionPath);
            if (prefab == null) throw new InvalidOperationException("no section prefab at " + SectionPath);
            var holder = new GameObject("Royal Vault (bot test)");
            holder.SetActive(false);
            var go = Object.Instantiate(prefab, holder.transform);
            go.name = prefab.name;
            section = go.GetComponent<PawnRushSection>();
            if (section == null) throw new InvalidOperationException(prefab.name + " has no PawnRushSection at its root");
            sectionRoot = section.transform;
            section.Configure(Slot, seed, TeamSize, ObstacleClock.Now);
            holder.SetActive(true);
            FindParts();

            var pawn = AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath);
            if (pawn == null) throw new InvalidOperationException("no pawn prefab at " + PawnPath);
            for (int i = 0; i < BotCount; i++)
            {
                var body = Object.Instantiate(pawn, World(new Vector3(0f, 0f, -12f)), sectionRoot.rotation);
                body.name = "Bot " + (i + 1);
                var bot = new Bot
                {
                    Index = i, Team = i % 2 == 0 ? Teams.White : Teams.Black, Body = body,
                    Driver = body.GetComponentInChildren<ICharacterDriver>(),
                    Policy = i < 4 ? Policy.Run : i < 8 ? Policy.Sprint : Policy.Jumper,
                    Piece = mix ? MixPiece(i) : PieceKind.Pawn,
                };
                if (bot.Driver == null) throw new InvalidOperationException("the pawn prefab has no ICharacterDriver");
                if (bot.Driver is ITeamAssignable member) member.AssignTeam(bot.Team);
                bot.Mini = bot.Driver as IMiniGamePawn;
                bot.Hips = bot.Driver.FollowTarget != null ? bot.Driver.FollowTarget.GetComponent<Rigidbody>() : null;
                bot.Parts = body.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger).ToArray();
                bot.ClimbScale = ChessPieces.Stats(bot.Piece).Climb;
                bots.Add(bot);
            }
            // 6. The pawn's climb, read by reflection, for every bot.
            FindClimbReader(bots[0].Body);
            foreach (var bot in bots) bot.Pawn = bot.Body.GetComponentInChildren(pawnType);
            // 7. Every bot threshold must be one its rule can meet, or the bots would wait for ever.
            AssertReachable();
            Place();
        }

        static void ParseArgs()
        {
            runs = Mathf.Clamp(Arg("-vaultBotRuns", 4), 1, 10);
            seed = Arg("-vaultBotSeed", 7);
            string beat = ArgText("-vaultBotBeat", "full").ToLowerInvariant();
            bool known = false;
            foreach (Probe p in Enum.GetValues(typeof(Probe)))
                if (p.ToString().ToLowerInvariant() == beat) { probe = p; known = true; }
            if (!known)
                throw new ArgumentException("-vaultBotBeat " + beat + " is none of " + string.Join("|", Enum.GetNames(typeof(Probe)).Select(n => n.ToLowerInvariant())));
            string pieces = ArgText("-vaultBotPieces", "pawn").ToLowerInvariant();
            if (pieces != "pawn" && pieces != "mix") throw new ArgumentException("-vaultBotPieces " + pieces + " is neither pawn nor mix");
            mix = pieces == "mix";
            // R928: where each probe's bots start (their highest checkpoint; StartRoute their way from there, SpawnSpot their
            // places); its finish line is Through's.
            switch (probe)
            {
                case Probe.Bridge: seedCp = 2; break;   // J1
                case Probe.Climb: seedCp = 3; break;    // the climb landing
                case Probe.Roof: seedCp = 4; break;     // the roof's apron
                case Probe.Scales:   // the terrace: all twelve at the scales together, the crowd test
                case Probe.ScalesJump: seedCp = 5; break;   // R928: the same, jumping without the dive (it must never carry)
                case Probe.Finale: seedCp = 6; break;   // the mint landing
                default: seedCp = 0; break;             // the forecourt (coins, full)
            }
            limit = probe == Probe.Full ? FullLimit : probe == Probe.Finale ? TailLimit : BeatLimit;
        }

        // R928: each probe's finish line - coins on its feet on J1 (R927 R-F4: not the hips over J1's lip on a hop that falls
        // short), bridge on its feet on the climb landing past the bridge, climb on its feet on the roof's apron, roof on its
        // feet on the terrace, scales on its feet on the mint landing past the chasm, finale and full at the exit.
        static bool Through(Bot bot, Vector3 p)
        {
            int beat = bot.Visit != null ? bot.Visit.Beat : -1;
            switch (probe)
            {
                case Probe.Coins: return beat == R.BeatJ1 && bot.Feet && OnTier(bot, R.Gallery);
                case Probe.Bridge: return beat == R.BeatClimb && p.z >= R.LandingZ0 + .5 && bot.Feet && OnTier(bot, R.Gallery);
                case Probe.Climb: return beat == R.BeatRoof && bot.Feet && OnTier(bot, R.Roof);
                case Probe.Roof: return beat == R.BeatTerrace && bot.Feet && OnTier(bot, R.Terrace);
                case Probe.Scales:
                case Probe.ScalesJump: return beat == R.BeatMintLanding && p.z >= R.ChasmZ1 + R.BodyHalf && bot.Feet && OnTier(bot, R.Terrace);
                default: return p.z >= R.ExitZ - .5 && p.y >= R.ExitY - .3;
            }
        }

        // The mix: one queen per policy, rooks among the runners and sprinters, a knight jumper, a bishop runner.
        static PieceKind MixPiece(int index)
        {
            switch (index)
            {
                case 2: case 6: case 10: return PieceKind.Queen;
                case 3: case 7: return PieceKind.Rook;
                case 11: return PieceKind.Knight;
                case 1: return PieceKind.Bishop;
                default: return PieceKind.Pawn;
            }
        }

        static void FindParts()
        {
            var content = sectionRoot.GetComponentsInChildren<Collider>(true);
            if (content.Length == 0) throw new InvalidOperationException("the vault built nothing (RoyalVaultSection did not build its Content)");
            foreach (var cp in sectionRoot.GetComponentsInChildren<CourseCheckpoint>(true)) checkpoints[cp.Number] = cp;
            roundDisc = content.FirstOrDefault(c => c.name == RoyalVaultBuilder.Names.VaultDoorDisc && !c.isTrigger);
            // R928: the great scales, read live (their roll and pitch, their riders), and the roof's wind jets by jet.
            scales = sectionRoot.GetComponentInChildren<VaultScales>(true);
            // R958: the coin field's guards (by type, whatever their root is named), their rounds read live and their hits heard.
            guards = sectionRoot.GetComponentInChildren<VaultGuards>(true);
            if (guards != null) guards.Struck += OnGuardStruck;
            int jets = 0;
            foreach (var jet in sectionRoot.GetComponentsInChildren<VaultWindJet>(true))
                if (jet.Jet >= 0 && jet.Jet < windJets.Length && windJets[jet.Jet] == null)
                {
                    windJets[jet.Jet] = jet;
                    jets++;
                }
            int punches = sectionRoot.GetComponentsInChildren<VaultDrawerPunch>(true).Length;
            int spawners = sectionRoot.GetComponentsInChildren<RollingSpawner>(true).Length;
            var movers = sectionRoot.GetComponentsInChildren<Obstacle>(true);
            Log("Section " + section.Id + " (" + section.DisplayName + ") at the origin as slot " + (Slot + 1) + ": " + content.Length + " colliders, "
                + movers.Length + " moving parts (" + string.Join(", ", movers.GroupBy(o => o.GetType().Name).Select(g => g.Count() + " " + g.Key)) + "), "
                + sectionRoot.GetComponentsInChildren<KillVolume>(true).Length + " kill volume(s), checkpoints "
                + string.Join(" ", checkpoints.Keys.OrderBy(k => k).Select(k => "CP" + k)) + ", " + section.Beats.Length + " beats; round door disc "
                + (roundDisc != null ? "found" : "MISSING (no round door pin watch)") + ", great scales "
                + (scales != null ? "found" : "MISSING (the bots take the pans as level)") + ", wind jets " + jets + "/" + windJets.Length
                + ", climb drawer punches " + punches + "/" + R.ClimbFiles * R.ClimbRows + ", roll spawners " + spawners + "/1, guards "
                + (guards == null ? "MISSING (the bots never mind them; the guard columns stay 0)"
                   : guards.Frame == null ? "found at " + guards.name + " but NOT configured (no frame: they never step)" : "found at " + guards.name));
            // The ramp's rolls as the spawner draws them (RollingSpawner.OnSection: the section's seed and start, its salt).
            rampRolls = new Rolls(R.RampRollLaneX, R.RampRollHoleZ, R.RampRollDrainZ, R.RampRollProfileZ, R.RampRollProfileY, R.RampRollSalt,
                                  R.RampRollRules());
            // The bots judge beats by the Rules' table (R.BeatAt); the section must describe the same one (RoyalVaultBuilder.Beats)
            // or the HUD and these reports would disagree.
            var table = RoyalVaultBuilder.Beats();
            bool same = section.Beats != null && section.Beats.Length == table.Length;
            for (int i = 0; same && i < table.Length; i++)
                same = section.Beats[i].name == table[i].name && section.Beats[i].min == table[i].min && section.Beats[i].max == table[i].max;
            if (!same) Log("WARNING: the section's beats are not RoyalVaultBuilder.Beats() (the prefab's Describe is stale?); the bots keep the Rules' table");
            if (!checkpoints.ContainsKey(seedCp)) throw new InvalidOperationException("the vault has no CP" + seedCp + " for this probe's start and respawns");
        }

        // Every bot to its start with a fresh crossing: its coin lane, highest checkpoint and way.
        static void Place()
        {
            var rng = new System.Random(seed * 7919 + run * 131 + (int)probe * 17);
            Array.Clear(climbSlots, 0, climbSlots.Length);
            ClearPlaces();
            for (int i = 0; i < bots.Count; i++)
            {
                var old = bots[i];
                var bot = bots[i] = new Bot
                {
                    Index = old.Index, Team = old.Team, Policy = old.Policy, Piece = old.Piece, Body = old.Body, Driver = old.Driver,
                    Mini = old.Mini, Pawn = old.Pawn, Hips = old.Hips, Parts = old.Parts, ClimbScale = old.ClimbScale,
                    LatchMargin = old.LatchMargin, LatchSafe = old.LatchSafe,
                };
                var spot = SpawnSpot(bot.Index) + new Vector3((float)(rng.NextDouble() - .5) * .3f, 0f, (float)(rng.NextDouble() - .5) * .3f);
                bot.Driver.Teleport(World(spot), sectionRoot.rotation);
                bot.Driver.SetCommand(default);
                // The coin lane by the bot's number: each policy's four bots two east, two west.
                bot.Lane = ((bot.Index / 2) % 2 == 0 ? 1f : -1f) * Fl(R.TowerLaneX);
                bot.HighestNumber = seedCp;
                bot.Highest = checkpoints.TryGetValue(seedCp, out var cp) ? cp : null;
                StartRoute(bot);
            }
            // The seed varies when each run starts, so the bots meet the devices at other phases of the shared clock.
            startAt = Time.time + SettleSeconds + (float)rng.NextDouble() * 3f;
        }

        // Two rows of six on the probe's starting floor (inside its checkpoint's trigger, and from R927 R-F5 on at least about
        // 0.8 m off an open edge, the spawn's 0.15 m jitter in; R928's floors).
        static Vector3 SpawnSpot(int index)
        {
            int col = index % 6, row = index / 6;
            switch (probe)
            {
                case Probe.Bridge:   // J1, its north edge open at the bridge, its south edge at the coins' landings
                    return new Vector3(Fl(R.J1X0) + 1.75f + 2.5f * col, Fl(R.Gallery), Fl(R.J1Z0) + (row == 0 ? 1.75f : 3.95f));
                case Probe.Climb:    // the landing, its south edge open at the bridge
                    return new Vector3(Fl(R.LandingX0) + 1f + 2f * col, Fl(R.Gallery), Fl(R.LandingZ0) + (row == 0 ? 1.35f : 2.75f));
                case Probe.Roof:     // the apron, its south edge the climb face's lip: where its queue stands
                    return ApronQueueSpot(index);
                case Probe.Scales:
                case Probe.ScalesJump:   // the terrace, its north edge open at the two lips
                    return new Vector3(Fl(R.TerraceX0) + 1.5f + 3f * col, Fl(R.Terrace), Fl(R.TerraceZ0) + (row == 0 ? 2.5f : 4f));
                case Probe.Finale:   // the mint landing, its south edge open at the two lips
                    return new Vector3(Fl(R.MintLandingX0) + 1.5f + 3f * col, Fl(R.Terrace), Fl(R.MintLandingZ0) + (row == 0 ? 2.1f : 3.9f));
                default:
                {
                    // PawnRushRound.StartSpots: each team three across at 1.5 / 3 / 4.5 m, rows 8 and 4 m in, white to the west.
                    int k = index / 2;
                    float x = 1.5f * (1 + k % 3), z = k < 3 ? 8f : 4f;
                    return new Vector3(index % 2 == 0 ? -x : x, Fl(R.Ground), z);
                }
            }
        }

        static void StartRun(float now)
        {
            runBegan = now;
            runClock = ObstacleClock.Now;
            if (run == 0 && mix)
            {
                foreach (var bot in bots)
                    if (bot.Piece != PieceKind.Pawn && bot.Driver is IPromotable piece) piece.Promote(bot.Piece);
                Log("Pieces: " + string.Join(", ", bots.Select(b => (b.Index + 1) + " " + b.Policy + " " + b.Piece)));
            }
            foreach (var bot in bots)
            {
                bot.Running = true;
                bot.Started = now;
                bot.CheckTime = now;
                bot.CheckAt = bot.Hips != null ? Local(bot.Hips.position) : Vector3.zero;
            }
            // R958: the guards' rounds as they stand (a round from before the run follows nobody of it).
            for (int g = 0; guards != null && g < R.GuardCount; g++)
            {
                var s = guards.State(g);
                roundPhase[g] = s.Phase;
                roundSince[g] = s.Since;
                roundBot[g] = null;
            }
            Log("Run " + (run + 1) + " started at " + S(now) + " s (clock " + runClock.ToString("0.00", CultureInfo.InvariantCulture) + ")");
            // From above, under every roof - the hall's, the mint hall's, the runout's and the lowest, the board's (clipped by the
            // near plane).
            if (run == 0 && !NoCapture)
                Later(20f, () => Picture("top", new Vector3(0f, 200f, Fl(R.ExitZ) / 2f), new Vector3(0f, 0f, Fl(R.ExitZ) / 2f + .01f), 60f,
                                         200f - Fl(R.BoardWallTop) + .1f));
        }

        // ------------------------------------------------------------------ the way (section frame)

        // The way on from checkpoint `cp` (a respawn): every stretch after it to the exit (R928: one way, CP0..CP7 along it).
        static void Resume(Bot bot, int cp) => Route(bot, cp);

        // A probe's first way: Resume's from its checkpoint.
        static void StartRoute(Bot bot) => Route(bot, seedCp);

        static void Route(Bot bot, int cp)
        {
            bot.Route.Clear();
            bot.Next = 0;
            bot.Going = bot.InAir = bot.ToForced = false;
            bot.RollLane = -1;
            ReleaseClimb(bot);
            bot.Stage = ClimbStage.None;
            // R928: its places freed, its scales' column and its board file chosen again from where it now stands.
            ReleasePlaces(bot);
            bot.BridgeLane = bot.GoingGap = -1;
            bot.BridgeHeldSince = -1f;
            // R958: no dodge goes on from here (a fall judged it, OnFall).
            bot.DodgeGuard = -1;
            bot.DodgeHop = false;
            bot.ScaleCol = 0;
            bot.ScaleFloor = -1;
            bot.StallSince = -1f;
            bot.BoardFile = bot.ToFile = bot.ToRank = 0;
            if (cp <= 1) AddCoins(bot, cp == 1);
            if (cp <= 2) AddBridge(bot);
            if (cp <= 3) bot.Route.Add(new Node(Step.Climb, Vector3.zero));
            if (cp <= 4) AddRoof(bot);
            if (cp <= 5) bot.Route.Add(new Node(Step.Scales, new Vector3(0f, Fl(R.Terrace), Fl(R.ChasmZ1) + 1.5f), 0, 1f));
            if (cp <= 6) AddMint(bot);
            AddFinale(bot);
        }

        // B the coins: to the lane's take-off opening, then top to top (Towers) onto J1; from CP1 (the rest pair) on from there.
        static void AddCoins(Bot bot, bool fromRest)
        {
            if (!fromRest) bot.Route.Add(new Node(Step.Pass, new Vector3(bot.Lane, Fl(R.Ground), Fl(R.ForecourtZ1) - 1.5f)));
            bot.TowerNode = fromRest ? R.TowerRest : 0;
            bot.Route.Add(new Node(Step.Towers, Vector3.zero));
            bot.Route.Add(new Node(Step.Pass, new Vector3(bot.Lane, Fl(R.Gallery), Fl(R.J1Z0) + 1.5f)));
        }

        // C-D J1 and the coin bridge (R928): hammer 1's step from J1 into the rest cell, hammer 2's from there onto the landing.
        static void AddBridge(Bot bot)
        {
            for (int i = 0; i < R.HammerAxleZ.Length; i++) bot.Route.Add(new Node(Step.Hammer, Vector3.zero, i));
        }

        // F-G the roof (R928): each cell of the gauntlet from the joint before it, then the drop off the walk's open north edge.
        static void AddRoof(Bot bot)
        {
            for (int c = 0; c < R.RoofCellCount; c++) bot.Route.Add(new Node(Step.Cell, Vector3.zero, c));
            bot.Route.Add(new Node(Step.Drop, Vector3.zero));
        }

        // I-J the mint landing to RampLineUp short of the coin chute ramp's foot (the ramp's step picks its roll lane and lines up
        // on it there, out of the sinking rolls' reach), then up the ramp past its rolls onto the balcony.
        const float RampLineUp = 3.5f;

        static void AddMint(Bot bot)
        {
            float x = Spread(bot, 3, 2f);
            bot.Route.Add(new Node(Step.Pass, new Vector3(x, Fl(R.Terrace), Fl(R.RampZ0) - RampLineUp), 0, 1f));
            bot.Route.Add(new Node(Step.Ramp, new Vector3(x, Fl(R.Finale), Fl(R.RampZ1) + 1f), 0, 1f));
        }

        // K-M the finale: through the round door, over the chess trap board, down the runout to the exit - the last node, never
        // "reached"; the finish line is the probe's (Through).
        static void AddFinale(Bot bot)
        {
            float y = Fl(R.Finale), x = Spread(bot, 5, 1.2f);
            bot.Route.Add(new Node(Step.VaultDoor, new Vector3(Fl(R.ExitX), y, RoundDoorOut + .3f), 0, 1f));
            bot.Route.Add(new Node(Step.Board, new Vector3(Fl(R.BoardSquareX(StartFile(bot))), y, Fl(R.BoardZ1) + 1f), 0, 1f));
            bot.Route.Add(new Node(Step.Pass, new Vector3(x, y, Fl(R.ArchZ0) - 1f), 0, 1f));
            bot.Route.Add(new Node(Step.Pass, new Vector3(x, Fl(R.ExitY), Fl(R.ExitZ))));
        }

        // Bots side by side instead of all on one spot (twelve bodies on one spot shove each other in).
        static float Spread(Bot bot, int lanes, float pitch) => ((bot.Index % lanes) - (lanes - 1) * .5f) * pitch;

        // R928: the Run's lines, by its number - over the bridge and along the roof's walk.
        static float BridgeRunLine(Bot bot) => Fl(R.BridgeCoinX) + Spread(bot, 3, BridgePitch);
        static float RoofRunLine(Bot bot) => Fl(R.RoofWalkX) + Spread(bot, 3, JointPitch);
        // The board's file a bot enters on: files 2..7 by its number (the files' middles; x 0 is the seam between d and e).
        static int StartFile(Bot bot) => 2 + bot.Index % 6;
        // Place q's offset across a line: the line first, then `pitch` west, then east.
        static float Across(int q, float pitch) => q == 1 ? -pitch : q == 2 ? pitch : 0f;

        // Where a bot that is through stands out of the way of those still coming (R928's floors).
        static Vector3 ParkSpot(Bot bot)
        {
            int k = bot.Index / 2;
            float side = bot.Index % 2 == 0 ? -1f : 1f;
            switch (probe)
            {
                case Probe.Coins:    // J1's ends, clear of the coins' landings and the bridge's front places
                    return new Vector3(side * (5f + (k % 3)), Fl(R.Gallery), Fl(R.J1Z0) + 1.55f + 1.6f * (k / 3));
                case Probe.Bridge:   // the landing's ends, clear of the bridge's arrivals
                    return new Vector3(side * (4f + .8f * (k % 3)), Fl(R.Gallery), Fl(R.LandingZ0) + 1.35f + 1.1f * (k / 3));
                case Probe.Climb:    // the apron's back and the first joint, clear of the climbers' lips
                    return bot.Index < 6 ? new Vector3(Fl(R.RoofWalkX0) + .5f + bot.Index, Fl(R.Roof), Fl(R.ApronZ1) - .45f)
                                         : new Vector3(Fl(R.RoofWalkX0) + .5f + (bot.Index - 6), Fl(R.Roof), JointMiddle(0));
                case Probe.Roof:     // the terrace's ends, clear of the drop's landing and the lips
                    return new Vector3(side * (6f + (k % 3)), Fl(R.Terrace), Fl(R.TerraceZ0) + 1.2f + 1.2f * (k / 3));
                case Probe.Scales:
                case Probe.ScalesJump:   // the mint landing's ends, clear of the lips (to 6.5 m off the middle) and the ramp's mouth
                    return new Vector3(side * (7.1f + .7f * (k % 3)), Fl(R.Terrace), Fl(R.MintLandingZ0) + 1.1f + 1.3f * (k / 3));
                default:
                {
                    // Past the arch, by the runout's walls, short of the finish line and clear of the way down its middle.
                    float x = Fl(R.RunoutHalf) - 2.2f + (k % 2), z = Fl(R.ArchZ1) + .5f + 1.2f * (k / 2);
                    return new Vector3(side * x, Fl(R.ExitY), z);
                }
            }
        }

        // ------------------------------------------------------------------ driving

        static void Drive(float now)
        {
            bool tracing = run == 0 && now >= nextTrace;
            if (tracing) nextTrace = now + TraceStep;
            double clock = ObstacleClock.Now;
            // The rolls gone through their grates are forgotten (a bot asks from a roll's Duration back at most).
            rampRolls?.Forget(clock - rampRolls.Duration - 1);
            foreach (var bot in bots)
            {
                if (!bot.Running || bot.Hips == null) continue;
                var p = Local(bot.Hips.position);
                if (bot.Done) { Park(bot, p); continue; }
                if (bot.FallPending) { bot.Driver.SetCommand(default); continue; }
                bot.Feet = OnFeet(bot);
                if (bot.Feet && bot.DownLog.Count > 0 && bot.UpAt < bot.DownLog[bot.DownLog.Count - 1].Value) bot.UpAt = now;   // up again
                // R958: down after a guard's hit until it stands again (a fall ends that time sooner, OnFall).
                if (bot.GuardDownAt >= 0f && bot.Feet && now - bot.GuardDownAt > .25f) CloseGuardDown(bot, now);
                bot.Ground = GroundY(bot.Hips.position);
                if (bot.Feet && now - bot.DrawerDownAt > .3f) bot.DrawerDownAt = -99f;   // up again after a drawer's knockdown
                // R929: a punch off the face drops the climber from up to 5.6 m - floored where it comes down (LandingImpact), a
                // knockdown the punch's: once a punch, within PunchLanding s of it (the punch itself floors nobody).
                if (bot.PunchedAt > bot.PunchDownAt && now - bot.PunchedAt < PunchLanding && bot.Mini != null && bot.Mini.Down) PunchLanded(bot, now);
                bot.Waiting = false;
                bot.WaitKind = null;
                bot.Grab = false;
                UpdateBeat(bot, p, now);
                if (bot.Feet)
                {
                    bot.FootVisit = bot.Visit;
                    bot.FootY = p.y;
                    bot.DropBeat = -1;
                }
                // R927 (R-F1): going down, the beat of the column it stood in - at its standing height over where the hips go under
                // it (the gap past an edge, the pit beside a coin) - else the stay it last stood in. False while FootY is NaN.
                else if (bot.DropBeat < 0 && p.y < bot.FootY - DropBelow)
                {
                    bot.DropBeat = R.BeatAt(p.x, bot.FootY, p.z);
                    if (bot.DropBeat < 0 && bot.FootVisit != null) bot.DropBeat = bot.FootVisit.Beat;
                }
                Progress(bot, p, now);
                Steer(bot, p, now, clock, out var dir, out bool jump);
                var step = StepOf(bot);
                // Pressing on without getting anywhere: a jump - not where the jumps are the step's own (the coins, the bridge's
                // gaps, the scales' hops, the ramp's bars) nor on the wall (a jump there is a lunge).
                bool own = step == Step.Towers || step == Step.Hammer || step == Step.Climb || step == Step.Scales || step == Step.Ramp;
                if (!own) jump |= Unstick(bot, dir, now);
                if (jump) bot.LastJump = now;
                // No sprint across the landing and up the face (the stamina is the climb's: it comes back from 0.8 s off the
                // sprint), nor while waiting. The Jumper runs where it times at the run's pace (RunsAt).
                // R928: a Run that gave up at the scales sprints there (their 3.3 m gaps want the sprint's jump and dive).
                // R929: a careful bot on the bridge sprints only on its way over what it timed at the sprint (GoSprint).
                bool sprint = step == Step.Hammer && Rule(bot, R.BeatBridge) != Policy.Run ? bot.Going && bot.GoSprint && !bot.Waiting
                              : (bot.Policy != Policy.Run || (step == Step.Scales && bot.GaveUp.Contains(R.BeatScales))) && step != Step.Climb && !bot.Waiting
                                && !(bot.Policy == Policy.Jumper && RunsAt(step));
                // R958: a careful bot stepping off a guard's shot line goes at its best pace (the Jumper too), until it holds.
                if (bot.DodgeGuard >= 0 && !bot.DodgeHop && !bot.Waiting) sprint = true;
                // R928: on a bridge coin the move is set against the coin's carry (R929: its turn at the clock).
                var ground = AgainstCarry(bot, p, dir, sprint, clock);
                if (tracing) Trace(bot, p, ground, jump, now, step);
                var move = WorldDir(ground);
                move.y = 0f;
                var aim = move.sqrMagnitude > 1e-4f ? move.normalized : sectionRoot.forward;
                // R928: the scales' dive, pressed once at its time (DiveAt, set with the hop's jump).
                bool dive = bot.DiveAt > 0f && now >= bot.DiveAt;
                if (dive)
                {
                    bot.DiveAt = -1f;
                    bot.ScaleDives++;
                }
                bot.Driver.SetCommand(new CharacterCommand { Move = move, Sprint = sprint, Jump = jump, Shove = dive, Grab = bot.Grab, Aim = aim });
                if (Through(bot, p))
                {
                    bot.Done = true;
                    bot.FinishedAt = now;
                    ReleaseClimb(bot);
                    ReleasePlaces(bot);
                    StallEnd(bot);
                    MadeGood(bot, now);
                    CloseVisit(bot, now);
                }
            }
        }

        // R928 (spec v6 3): a bot standing on a bridge coin is carried by it - the coin's turn at its hips (BridgeCoinCarryX/Z) -
        // so the move a step asks for over the ground (`dir`: toward where it goes, or nothing to hold its spot) is set against
        // the carry: across the way the carry is cancelled first, as far as the top speed allows, and along the way what is left
        // goes on (or brakes). Held still, the move is the carry backwards. Off the coins, in the air or down, the move is the
        // step's. R929: the carry is the coin's turn at the clock (it spins and stops by its slots).
        static Vector3 AgainstCarry(Bot bot, Vector3 p, Vector3 dir, bool sprint, double clock)
        {
            if (!bot.Feet || bot.InAir || float.IsNaN(bot.Ground) || Mathf.Abs(bot.Ground - Fl(R.Gallery)) > .3f) return dir;
            int coin = R.BridgeCoinAt(p.x, p.z);
            if (coin < 0) return dir;
            var carry = new Vector3(Fl(R.BridgeCoinCarryX(coin, p.x, p.z, clock)), 0f, Fl(R.BridgeCoinCarryZ(coin, p.x, p.z, clock)));
            double speed = sprint && Stamina(bot) >= SprintStamina ? R.SprintSpeed : R.RunSpeed;
            float top = Mathf.Max(.5f, Fl(speed * ChessPieces.Stats(bot.Piece).Move));
            var flat = Flat(dir);
            float share = Mathf.Min(1f, flat.magnitude);
            if (share < 1e-3f) return Vector3.ClampMagnitude(-carry / top, 1f);
            var way = flat / flat.magnitude;
            var across = -(carry - Vector3.Dot(carry, way) * way) / top;
            float a = across.magnitude;
            if (a >= 1f) return across / a;
            float room = Mathf.Sqrt(1f - a * a), on = Mathf.Clamp((share * top - Vector3.Dot(carry, way)) / top, -room, room);
            return across + way * on;
        }

        static void Steer(Bot bot, Vector3 p, float now, double clock, out Vector3 dir, out bool jump)
        {
            dir = Vector3.zero;
            jump = false;
            for (int guard = 0; guard < 12 && bot.Next < bot.Route.Count; guard++)
            {
                var node = bot.Route[bot.Next];
                bool active;
                switch (node.Kind)
                {
                    case Step.Pass:
                        active = bot.Next == bot.Route.Count - 1 || Flat(node.At - p).magnitude >= node.Reach;
                        if (active) dir = Toward(p, node.At);
                        break;
                    case Step.Towers: active = Towers(bot, p, now, clock, out dir, out jump); break;
                    case Step.Hammer: active = Hammer(bot, node, p, now, clock, out dir, out jump); break;
                    case Step.Climb: active = ClimbFace(bot, p, now, clock, out dir, out jump); break;
                    case Step.Cell: active = Cell(bot, node, p, clock, out dir); break;
                    case Step.Drop: active = Drop(bot, p, out dir); break;
                    case Step.Scales: active = Scales(bot, p, now, clock, out dir, out jump); break;
                    case Step.Ramp: active = Ramp(bot, p, now, clock, out dir, out jump); break;
                    case Step.VaultDoor: active = VaultDoor(bot, p, clock, out dir); break;
                    case Step.Board: active = Board(bot, p, clock, out dir); break;
                    default: active = false; break;
                }
                if (active) return;
                // Through a device's step: it met the device (R927 R-F3). The step's own choices end with it (the roll lane, the
                // board's square) and its own places (EndStep).
                if (node.Kind != Step.Pass) bot.Met.Add(node.Kind);
                EndStep(bot, node);
                bot.Next++;
                bot.Going = bot.InAir = false;
                bot.RollLane = -1;
                bot.ToFile = bot.ToRank = 0;
                bot.ToForced = false;
            }
        }

        // R928: the places a step holds end with it - but those the next step takes over (hammer 1's step claims the rest cell's
        // place hammer 2's step waits on; a roof cell's claims the place in the joint after it, the next cell's or the drop's).
        static void EndStep(Bot bot, Node node)
        {
            switch (node.Kind)
            {
                case Step.Hammer:
                    // R929: hammer 1's step frees J1's front and coin 1's places (the rest cell's is hammer 2's), hammer 2's the rest.
                    if (node.Device == 0) { Free(frontPlaces, bot); FreeRange(coinPlaces, CoinPlace(0, 0), BridgeLanes, bot); }
                    else Free(coinPlaces, bot);
                    bot.BridgeHeldSince = -1f;
                    bot.GoingGap = -1;
                    break;
                case Step.Cell: FreeJoint(bot, node.Device); break;
                case Step.Drop: Free(jointPlaces, bot); break;
                case Step.Scales: Free(scalePlaces, bot); StallEnd(bot); break;
                case Step.VaultDoor: Free(doorPlaces, bot); break;
            }
        }

        // The step the bot is on (a Pass past its way's end).
        static Step StepOf(Bot bot) => bot.Next < bot.Route.Count ? bot.Route[bot.Next].Kind : Step.Pass;

        // Where the Jumper moves at the pace it times at (the run's), not at a sprint: the coins (the pistons' and the gems'
        // hops) and R928 the roof's cells; where coming early is as bad as late: the ramp's rolls, the round door (still shut).
        // At the scales a sprint only carries a hop the further, at the board it only leaves more time. R929: on the bridge it
        // times at the sprint while its stamina holds and moves as it timed (Drive, GoSprint).
        static bool RunsAt(Step step) => step == Step.Towers || step == Step.Cell || step == Step.Ramp || step == Step.VaultDoor;

        // Waiting at a device: it met the device (R927 R-F3).
        static void Wait(Bot bot, string kind)
        {
            bot.Waiting = true;
            bot.WaitKind = kind;
            var step = StepOf(bot);
            if (step != Step.Pass) bot.Met.Add(step);
        }

        // Standing at a spot: there, or back onto it.
        static Vector3 Hold(Vector3 p, Vector3 at) => Flat(at - p).magnitude > .3f ? Toward(p, at) : Vector3.zero;

        // R928: standing at a spot with little room about it (a roof joint is 1 m long, the scales' places are RunUp off an
        // edge): eased onto it, to 0.1 m.
        static Vector3 HoldTight(Vector3 p, Vector3 at)
        {
            var off = Flat(at - p);
            float d = off.magnitude;
            return d > .1f ? off / Mathf.Max(d, .5f) : Vector3.zero;
        }

        // R928: on toward a spot at the top speed until 0.2 m short of it, then nothing (the body runs on onto it).
        static Vector3 ToStop(Vector3 p, Vector3 at) => Flat(at - p).magnitude > .2f ? Toward(p, at) : Vector3.zero;

        // Whether the bot stands (its speed along +z under half of v): a time model then adds Startup.
        static bool Standing(Bot bot, double v) => bot.Hips == null || LocalDir(bot.Hips.linearVelocity).z < .5 * v;

        // Its ground is the tier's floor (within 0.3 m).
        static bool OnTier(Bot bot, double y) => !float.IsNaN(bot.Ground) && Mathf.Abs(bot.Ground - Fl(y)) < .3f;

        // A landing after a hop (the bridge's, the scales'): down on a floor, not just over it at the top of the hop; never stuck in
        // the air.
        static void Landed(Bot bot, Vector3 p, float now)
        {
            if (!bot.InAir || !bot.Feet || now - bot.TakeoffTime <= .25f) return;
            if (p.y - bot.Ground < Touchdown || now - bot.TakeoffTime > 1.2f)
            {
                bot.InAir = false;
                bot.SettledOn = now;
            }
        }

        // ---- V01 the coins (B; R928, spec v6 2: the lanes at x -+3.2, the gems over three gaps). Tops: 0 the forecourt,
        // 1..TowerCount the rows (TowerRest the overlapping rest pair), TowerCount + 1 J1. Aimed at the next top's middle; a jump
        // on its feet within TakeoffEdge of the current top's edge toward it, or once a ray 0.25 m ahead of the hips no longer
        // finds the current top. The Jumper waits while another bot stands on the next top's middle, and on the rest takes the
        // other lane if that one is free (R725). The tops of rows TowerPistonFirst.. ride their pistons (TopY at the clock), and
        // before a hop off or onto one, or over a gem's gap (Timed), the Sprint and the Jumper stop within HopDecide of the edge
        // until the hop goes (HopHeld: the pistons' TowerHopOk, CoinHopGoes), then run to the edge and jump; the Run hops blind.
        // R958: before all that, a careful bot under a guard's shot coming steps off its line or hops on at once (GuardDodge).
        static bool Towers(Bot bot, Vector3 p, float now, double clock, out Vector3 dir, out bool jump)
        {
            dir = Vector3.zero;
            jump = false;
            int j1 = R.TowerCount + 1;
            if (bot.Feet && !float.IsNaN(bot.Ground))
            {
                int top = TopUnder(p, bot.Ground, clock);
                // Down on it, not just over it at the top of the hop (on its feet already counts 0.8 m up); never stuck in the air.
                bool down = p.y - bot.Ground < Touchdown || now - bot.TakeoffTime > 1.2f;
                if (bot.InAir && now - bot.TakeoffTime > .25f && down) JumpLanded(bot, p, top, now);
                // The top it stands on, forward or back (knocked back down a row, it climbs on from there).
                if (!bot.InAir && top >= 0) bot.TowerNode = top;
            }
            if (bot.TowerNode >= j1) return false;
            int k = bot.TowerNode, next = k + 1, side = LaneSide(bot.Lane);
            var rule = Rule(bot, R.BeatCoins);
            bool careful = rule == Policy.Jumper, timed = rule != Policy.Run && Timed(k);
            var aim = TopAim(bot.Lane, next, clock);
            if (rule != Policy.Run && GuardDodge(bot, p, k, next, side, rule, careful, timed, aim, now, clock, out var away))
            {
                dir = away;
                return true;
            }
            if ((k == 0 || k == R.TowerRest) && !bot.InAir && bot.Feet)
            {
                if (k == R.TowerRest && careful && !bot.Going && now - bot.LaneSwitchedAt > 2f && Taken(bot, aim)
                    && !Taken(bot, TopAim(-bot.Lane, next, clock)))
                {
                    bot.Lane = -bot.Lane;
                    side = LaneSide(bot.Lane);
                    bot.LaneSwitchedAt = now;
                    aim = TopAim(bot.Lane, next, clock);
                }
                // Lined up with its lane before the jump: the forecourt's take-off opening (rail stubs either side of it), the
                // rest's own stack - crossed over by the pair's middle line, the neck's widest.
                if (Mathf.Abs(p.x - bot.Lane) > .5f)
                {
                    dir = Toward(p, new Vector3(bot.Lane, p.y, LineUpZ(k)));
                    return true;
                }
            }
            dir = Toward(p, aim);
            if (bot.InAir || !bot.Feet) return true;
            float edge = EdgeAhead(k, p, dir);
            // The Jumper waits for a free top, and both timing bots for a timed hop to go, only before their run-up (Going: set
            // off for this jump). Once on their way they jump, as a careful player does: stopping on the way, the Jumper slid off
            // the edge (R725, walk seed 7).
            if (!bot.Going && edge < HopDecide && ((careful && next < j1) || timed))
            {
                if (careful && next < j1 && Taken(bot, aim))
                {
                    Wait(bot, "coin");
                    dir = Vector3.zero;
                    return true;
                }
                if (timed)
                {
                    double v = Pace(bot, rule), at = clock + (Standing(bot, v) ? Startup : 0) + Math.Max(0, edge - TakeoffEdge) / v;
                    string held = HopHeld(k, side, at, v, HopMargin(rule));
                    if (held != null)
                    {
                        Wait(bot, held);
                        dir = Vector3.zero;
                        return true;
                    }
                }
                bot.Going = true;
            }
            if (now - bot.SettledOn < .15f || now - bot.LastJump < .6f) return true;
            if (edge <= TakeoffEdge || !TopAhead(p, dir, TopY(k, side, clock)))
            {
                jump = true;
                bot.InAir = true;
                bot.Going = false;
                bot.TakeoffAt = p;
                bot.TakeoffEdge = edge;
                bot.TakeoffFrom = k;
                bot.TakeoffTo = next;
                bot.TakeoffTime = now;
                JumpRow(bot, "takeoff", p, k, next, edge, float.NaN, now);
            }
            return true;
        }

        // A hop off row k that a timing bot plans: off or onto a piston row, or over a gem's gap (R928: after rows 2, 4 and 6).
        static bool Timed(int k) => R.TowerMoves(k) || R.TowerMoves(k + 1) || R.GemAfterRow(k) >= 0;

        // Why a timing bot holds before the hop off row k on lane `side` it would take off for at `at` at v, m either side (R928):
        // "coin" while the pistons would not let it land (TowerHopOk at the take-off), "gem" while CoinHopGoes - the landing and,
        // over a gem's gap, its swing - fails from the moment the hips pass the row's edge (TakeoffEdge after the take-off); null
        // when it goes.
        static string HopHeld(int k, int side, double at, double v, double m)
        {
            if (R.TowerMoves(k) || R.TowerMoves(k + 1))
                for (int i = -1; i <= 1; i++)
                    if (!R.TowerHopOk(k, side, at + i * m, v)) return "coin";
            if (R.GemAfterRow(k) < 0) return null;
            double edge = at + TakeoffEdge / v;
            for (int i = -1; i <= 1; i++)
                if (!R.CoinHopGoes(k, side, edge + i * m, v)) return "gem";
            return null;
        }

        // A coin lane's side (R.SideWest, R.SideEast).
        static int LaneSide(float laneX) => laneX < 0f ? R.SideWest : R.SideEast;

        // Row k's radius (k = 1..TowerCount), its top on lane `side` at the clock (the forecourt 0 high, J1 the next step after
        // the last row, the piston rows where their pistons stand).
        static float Radius(int k) => Fl(R.TowerDiameter(k)) / 2f;
        static float TopY(int k, int side, double clock) =>
            k <= 0 ? Fl(R.Ground) : k > R.TowerCount ? Fl(R.Gallery) : Fl(R.TowerTop(k, side, clock));

        // Where a bot lines up with its lane: short of the forecourt's flat edge, on the rest along the pair's middle line.
        static float LineUpZ(int k) => k == 0 ? Fl(R.ForecourtZ1) - 1.4f : Fl(R.TowerZ(k));

        static Vector3 TopAim(float lane, int next, double clock) =>
            new Vector3(lane, TopY(next, LaneSide(lane), clock), next > R.TowerCount ? Fl(R.J1Z0) + 1.5f : Fl(R.TowerZ(next)));

        // Which top the bot stands on (its ground's height at the clock and footprint), -1 none of them.
        static int TopUnder(Vector3 p, float ground, double clock)
        {
            float lane = Fl(R.TowerLaneX);
            int near = p.x < 0f ? R.SideWest : R.SideEast;
            for (int k = 0; k <= R.TowerCount + 1; k++)
            {
                if (Mathf.Abs(ground - TopY(k, near, clock)) > .25f) continue;
                if (k == 0) { if (p.z <= R.ForecourtZ1 + .1f) return k; continue; }
                if (k > R.TowerCount) { if (p.z >= R.J1Z0 - .1f) return k; continue; }
                float z = Fl(R.TowerZ(k)), r = Radius(k);
                for (int side = -1; side <= 1; side += 2)
                    if (Flat(p - new Vector3(side * lane, 0f, z)).magnitude <= r + .1f) return k;
            }
            return -1;
        }

        // Metres along `dir` from the hips to the edge of top k (the forecourt's flat north edge, a stack's rim on the hips' side).
        static float EdgeAhead(int k, Vector3 p, Vector3 dir)
        {
            if (k == 0)
            {
                float edgeZ = Fl(R.ForecourtZ1);
                return dir.z > .05f ? (edgeZ - p.z) / dir.z : edgeZ - p.z;
            }
            float r = Radius(k);
            var c = new Vector3(p.x >= 0f ? Fl(R.TowerLaneX) : -Fl(R.TowerLaneX), 0f, Fl(R.TowerZ(k)));
            var d = Flat(p - c);
            float b = Vector3.Dot(d, dir), disc = b * b - (d.sqrMagnitude - r * r);
            return disc < 0f ? 0f : -b + Mathf.Sqrt(disc);
        }

        // How far inside top k's edge a point is (negative: outside; the rest pair: the stack it is nearer the middle of).
        static float InsideTop(int k, Vector3 p)
        {
            if (k == 0) return Fl(R.ForecourtZ1) - p.z;
            if (k > R.TowerCount) return p.z - Fl(R.J1Z0);
            float r = Radius(k), z = Fl(R.TowerZ(k)), lane = Fl(R.TowerLaneX);
            return Mathf.Max(r - Flat(p - new Vector3(lane, 0f, z)).magnitude, r - Flat(p - new Vector3(-lane, 0f, z)).magnitude);
        }

        // A ray down 0.25 m ahead of the hips still finds the current top (or something as high).
        static bool TopAhead(Vector3 p, Vector3 dir, float topY)
        {
            var from = World(p + dir * .25f + Vector3.up * .1f);
            float length = Mathf.Max(.3f, p.y - topY + .5f);
            int n = Physics.RaycastNonAlloc(from, -sectionRoot.up, under, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (under[i].collider.GetComponentInParent<ICharacterDriver>() != null) continue;
                if (Local(under[i].point).y >= topY - .15f) return true;
            }
            return false;
        }

        // Another bot standing on that top's middle.
        static bool Taken(Bot self, Vector3 top)
        {
            foreach (var other in bots)
            {
                if (other == self || !other.Running || other.Done || other.FallPending || other.Hips == null) continue;
                var q = Local(other.Hips.position);
                if (q.y < top.y - .3f || q.y > top.y + 1.6f) continue;
                if (Flat(q - top).magnitude < TopTaken) return true;
            }
            return false;
        }

        static void JumpLanded(Bot bot, Vector3 p, int top, float now)
        {
            bot.InAir = false;
            bot.Going = false;
            bot.SettledOn = now;
            JumpRow(bot, "land", p, bot.TakeoffFrom, top, top >= 0 ? InsideTop(top, p) : float.NaN, Flat(p - bot.TakeoffAt).magnitude, now);
        }

        // ---- R958 the coin field's guards (RoyalVaultRules.Guards; VaultGuards, read live as the scales are): six on ledges up
        // the side walls, three a side, each watching its own lane's half of two rows (1-2, 3-4, 5-6). A pawn in a guard's band
        // is followed (Track: GuardSpotSeconds turning to it, then GuardAimSeconds of a red laser on its chest), the laser locks
        // (Lock, GuardLockSeconds) and the shot goes down the locked line (Reload), knocking down and pushing whoever it passes
        // near. GuardWatch reads every guard's round each tick - the bot it follows (its gun on that chest, GuardTargetReach), the
        // shot fired at that bot - and ends the dodges whose shot is past; VaultGuards.Struck tells the hits (OnGuardStruck).
        // GuardDodge is the careful bots' answer on the coins (Towers); the Run never minds the guards.

        // The guards' frame (the Rules' section frame: the vault's Content), the section's while they have none.
        static Transform GuardFrame => guards != null && guards.Frame != null ? guards.Frame : sectionRoot;

        // A bot's chest as the guards aim at it, in their frame: GuardAimLift over where they see it (ImportedObstacleActor's
        // Position: a ragdoll pawn's LaunchFrom, the ground point under its hips).
        static Vector3 GuardChest(Bot bot)
        {
            var at = bot.Driver is ILaunchable feet ? feet.LaunchFrom : bot.Hips.position;
            return GuardFrame.InverseTransformPoint(at) + Vector3.up * Fl(R.GuardAimLift);
        }

        // A guard's gun point (its frame): the chest it follows, or where its laser locked.
        static Vector3 GuardAim(R.GuardState s) => new Vector3(Fl(s.AimX), Fl(s.AimY), Fl(s.AimZ));

        // The running bot whose chest is nearest a gun point, within `reach` (null: none).
        static Bot ChestAt(Vector3 aim, float reach)
        {
            Bot best = null;
            float near = reach;
            foreach (var bot in bots)
            {
                if (!bot.Running || bot.Done || bot.FallPending || bot.Hips == null) continue;
                float d = (GuardChest(bot) - aim).magnitude;
                if (d > near) continue;
                near = d;
                best = bot;
            }
            return best;
        }

        // Each tick, before the bots steer: every guard's round as it now stands. A new round (Track, or a Lock whose Track went
        // unseen) follows the bot whose chest the gun is on (GuardTracked); a shot fired (Reload) is one at that bot (GuardShots).
        // Then every dodge whose shot is now past its bot ends: it worked (a hit ends one sooner, OnGuardStruck).
        static void GuardWatch(float now)
        {
            if (guards == null) return;
            for (int g = 0; g < R.GuardCount; g++)
            {
                var s = guards.State(g);
                if (s.Phase == roundPhase[g] && s.Since == roundSince[g]) continue;
                var was = roundPhase[g];
                roundPhase[g] = s.Phase;
                roundSince[g] = s.Since;
                string name = "guard " + (g + 1);
                switch (s.Phase)
                {
                    case R.GuardPhase.Track:
                    case R.GuardPhase.Lock:
                        if (s.Phase == R.GuardPhase.Track || was != R.GuardPhase.Track) roundBot[g] = null;   // a new round
                        if (roundBot[g] == null)
                        {
                            roundBot[g] = ChestAt(GuardAim(s), GuardTargetReach);
                            if (roundBot[g] != null) roundBot[g].GuardTracked++;
                        }
                        if (roundBot[g] != null) GuardRow(roundBot[g], name + (s.Phase == R.GuardPhase.Track ? " track" : " lock"), now);
                        break;
                    case R.GuardPhase.Reload:
                        guardShotsSeen++;
                        if (roundBot[g] != null)
                        {
                            roundBot[g].GuardShots++;
                            GuardRow(roundBot[g], name + " shot", now);
                        }
                        roundBot[g] = null;
                        break;
                    default:
                        roundBot[g] = null;
                        break;
                }
            }
            double clock = ObstacleClock.Now;
            foreach (var bot in bots)
                if (bot.DodgeGuard >= 0 && clock >= bot.DodgePast) EndDodge(bot, true, now);
        }

        // A careful bot on top k of the coins (Towers): a guard whose laser is locked (Lock), or whose shot is due within DodgeLead
        // s (Track), with its gun's point within DodgeNear of the bot's chest, is a shot coming. The bot goes on at once - the hop
        // it waits for if that hop goes now (the Rules' word: HopHeld at DodgeHopMargin; for the Jumper the next top free), or
        // its way on - when that carries the body DodgeStep off the shot's line on the floor by the time the shot reaches it
        // (a dodge by the hop on: the coins' own steering takes it on, Going if it hops). Else it steps across the line to
        // DodgeStep off it - on the side of its top's middle, or on the side it already stands if it is DodgeKeepSide off; the
        // other side if that one leaves no DodgeRoom inside its top; three quarters of the way at worst - and holds there (a
        // "guard" wait) until the shot is DodgeBeyond past it (GuardWatch). No room anywhere: it stands (no dodge). True while
        // it steers a step (`dir`).
        static bool GuardDodge(Bot bot, Vector3 p, int k, int next, int side, Policy rule, bool careful, bool timed, Vector3 aim, float now,
                               double clock, out Vector3 dir)
        {
            dir = Vector3.zero;
            if (guards == null) return false;
            if (bot.DodgeGuard >= 0)
            {
                if (bot.DodgeHop) return false;
                dir = HoldTight(p, bot.DodgeTo);
                if (Flat(bot.DodgeTo - p).magnitude < DodgeThere) Wait(bot, GuardWait);
                return true;
            }
            if (bot.InAir || !bot.Feet || k < 1 || k > R.TowerCount) return false;
            var chest = GuardChest(bot);
            int g = -1;
            var s = default(R.GuardState);
            for (int i = 0; i < R.GuardCount && g < 0; i++)
            {
                var state = guards.State(i);
                bool coming = state.Phase == R.GuardPhase.Lock || (state.Phase == R.GuardPhase.Track && R.GuardFireAt(state) - clock < DodgeLead);
                if (!coming || (GuardAim(state) - chest).magnitude > DodgeNear) continue;
                g = i;
                s = state;
            }
            if (g < 0) return false;
            double fire = R.GuardFireAt(s);
            if (g == bot.DodgedGuard && Math.Abs(fire - bot.DodgedShot) < 1e-3) return false;
            // The shot's line (the guards' frame): n across it on the floor, the chest's offset across it, how far along it the
            // chest is from the muzzle; when the shot reaches the chest, and when it is DodgeBeyond past.
            R.GuardShotLine(g, s, out double mx, out double my, out double mz, out double dx, out double dy, out double dz);
            var u = new Vector2(Fl(dx), Fl(dz));
            if (u.sqrMagnitude < 1e-6f) u = new Vector2(-R.GuardSide(g), 0f);
            u.Normalize();
            var n = new Vector3(-u.y, 0f, u.x);
            float off = (chest.x - Fl(mx)) * n.x + (chest.z - Fl(mz)) * n.z;
            double along = Math.Max(0, (chest.x - mx) * dx + (chest.y - my) * dy + (chest.z - mz) * dz);
            double reaches = fire + along / R.GuardShotSpeed, past = fire + (along + DodgeBeyond) / R.GuardShotSpeed;
            // Going on at once - what the coins' own steering does next, at the bot's pace (Startup from standing): within
            // HopDecide of the edge (or set off already) the run to the edge and the hop if it goes now (set off: the Jumper's
            // next top free, and HopHeld at DodgeHopMargin - the Rules' word, CoinHopGoes - for a timed one), else nothing (it
            // would hold); farther back the walk on to the HopDecide line, where it decides again (on, for an untimed hop with the
            // next top free). It goes on if that carries the body DodgeStep off the line by the time the shot reaches it.
            var way = Toward(p, aim);
            bool lined = k != R.TowerRest || Mathf.Abs(p.x - bot.Lane) <= .5f;
            if (lined && way.sqrMagnitude > 0f)
            {
                double v = Pace(bot, rule), startup = Standing(bot, v) ? Startup : 0;
                float edge = EdgeAhead(k, p, way);
                bool free = !(careful && next <= R.TowerCount && Taken(bot, aim)), within = bot.Going || edge <= HopDecide;
                bool goes = bot.Going || (free && (!timed || HopHeld(k, side, clock + startup + Math.Max(0, edge - TakeoffEdge) / v, v, DodgeHopMargin) == null));
                double cap = within ? (goes ? double.PositiveInfinity : 0) : timed || !free ? Math.Max(0, edge - HopDecide) : double.PositiveInfinity;
                double travel = Math.Min(v * Math.Max(0, reaches - clock - startup), cap);
                var across = GuardFrame.InverseTransformDirection(WorldDir(way));
                if (Mathf.Abs(off + (across.x * n.x + across.z * n.z) * Fl(travel)) >= DodgeStep)
                {
                    if (within && goes) bot.Going = true;
                    StartDodge(bot, g, fire, past, true, p, now);
                    return false;
                }
            }
            // Else the step across the line.
            var pg = GuardFrame.InverseTransformPoint(World(p));
            var mid = GuardFrame.InverseTransformPoint(World(new Vector3(p.x >= 0f ? Fl(R.TowerLaneX) : -Fl(R.TowerLaneX), p.y, Fl(R.TowerZ(k)))));
            int first = Mathf.Abs(off) >= DodgeKeepSide ? (off > 0f ? 1 : -1) : ((mid.x - pg.x) * n.x + (mid.z - pg.z) * n.z >= 0f ? 1 : -1);
            for (int i = 0; i < 4; i++)
            {
                int sign = i % 2 == 0 ? first : -first;
                float share = i < 2 ? 1f : .75f;
                var to = Local(GuardFrame.TransformPoint(pg + n * ((sign * DodgeStep - off) * share)));
                to.y = p.y;
                if (InsideTop(k, to) < DodgeRoom) continue;
                StartDodge(bot, g, fire, past, false, to, now);
                bot.Going = false;
                dir = HoldTight(p, to);
                return true;
            }
            return false;
        }

        // A dodge begins: counted as tried (and as a hop on), its shot kept so that shot is never dodged twice.
        static void StartDodge(Bot bot, int g, double fire, double past, bool hop, Vector3 to, float now)
        {
            bot.DodgeGuard = bot.DodgedGuard = g;
            bot.DodgedShot = fire;
            bot.DodgePast = past;
            bot.DodgeHop = hop;
            bot.DodgeTo = to;
            bot.GuardDodges++;
            if (hop) bot.GuardDodgeHops++;
            GuardRow(bot, "dodge " + (g + 1) + (hop ? " hop" : " step"), now);
        }

        // A dodge ends: it worked unless its shot hit the bot (OnGuardStruck) or the bot fell first (OnFall).
        static void EndDodge(Bot bot, bool worked, float now)
        {
            if (bot.DodgeGuard < 0) return;
            if (worked) bot.GuardDodged++;
            GuardRow(bot, "dodge " + (bot.DodgeGuard + 1) + (worked ? " worked" : " failed"), now);
            bot.DodgeGuard = -1;
            bot.DodgeHop = false;
        }

        // A guard's hit (VaultGuards.Struck, raised in the authority's physics step): counted, the time down after it begins, a
        // dodge of that guard's shot did not work, and it is a hit as any device's (Hit: a knockdown by the device "guard", the
        // beat's hits, the give-up rule, hits.csv) with the push VaultGuards gives - GuardPush along the shot across the floor,
        // GuardLift up.
        static void OnGuardStruck(int g, ObstacleActor actor)
        {
            if (actor == null || sectionRoot == null || guards == null) return;
            var who = actor.gameObject;
            var bot = bots.FirstOrDefault(b => b.Driver is Component c && c != null && c.gameObject == who);
            if (bot == null || !bot.Running || bot.Done) return;
            float now = Time.time;
            bot.GuardHits++;
            bot.GuardHitAt = now;
            if (bot.Visit != null) bot.Visit.GuardHits++;
            if (bot.GuardDownAt < 0f)
            {
                bot.GuardDownAt = now;
                bot.GuardDownVisit = bot.Visit;
            }
            if (bot.DodgeGuard == g) EndDodge(bot, false, now);
            string kind = "guard " + (g + 1);
            GuardRow(bot, kind + " hit", now);
            R.GuardPushWay(g, guards.State(g), out double px, out double pz);
            var push = GuardFrame.TransformDirection(new Vector3(Fl(px), 0f, Fl(pz))) * Fl(R.GuardPush) + Vector3.up * Fl(R.GuardLift);
            Hit(bot, kind, LocalDir(push), Fl(R.GuardKnockdown), -1);
        }

        // The time down after a guard's hit ends (on its feet again, in the pit, or the run's end): the bot's and its stay's.
        static void CloseGuardDown(Bot bot, float now)
        {
            if (bot.GuardDownAt < 0f) return;
            float down = Mathf.Max(0f, now - bot.GuardDownAt);
            bot.GuardDown += down;
            if (bot.GuardDownVisit != null) bot.GuardDownVisit.GuardDown += down;
            bot.GuardDownAt = -1f;
            bot.GuardDownVisit = null;
        }

        // A guard's event in trace.csv, in every run as the coins' hops are: the round that follows the bot (track, lock), the shot
        // at it, a hit, its dodges and how they ended; top_from is the top it stands on.
        static void GuardRow(Bot bot, string what, float now)
        {
            var p = bot.Hips != null ? Local(bot.Hips.position) : Vector3.zero;
            var v = bot.Hips != null ? LocalDir(bot.Hips.linearVelocity) : Vector3.zero;
            traceRows.Append(string.Join(",", ProbeName, bot.Index + 1, bot.Policy, F(now - bot.Started), F(p.x), F(p.y), F(p.z), F(v.x), F(v.y), F(v.z),
                                         "", "", bot.Feet ? 1 : 0, "", "", 0, bot.Waiting ? 1 : 0, run + 1, bot.Piece,
                                         BeatName(bot.Visit != null ? bot.Visit.Beat : -1), StepOf(bot), what, bot.TowerNode, "", "", "", "", "", "")).Append('\n');
        }

        // ---- D the coin bridge under the V04 dial hammers (spec v6 3, R928; R929): two steps, one a hammer - hammer 1's from J1
        // over coin 1 and its zone into the rest cell, hammer 2's from there over its zone and coin 3 onto the climb landing. Every
        // bot hops each gap it comes to (BridgeHop: J1's north edge, the two seams, the landing's edge) and on a coin has its move
        // set against the coin's carry at the clock (AgainstCarry, Drive). The Run walks its line straight through, blind. R929:
        // the others keep a lane - its places FrontSpot at J1's north edge (queued on J1's ends while all are taken) and CoinSpot
        // on each coin's middle, each claimed before the way onto it (CoinPlace) - and decide gap by gap (GapAhead): on J1 the hop
        // onto coin 1 (EdgeHeld: coin 1 calm through it, no sweep on to its middle); on coin 1 hammer 1's zone with its seam
        // (ZoneHeld: the pass under the head inside one clear window, both coins calm through the seam's hop, the way timed over
        // the turning coins) from where it lands, walking on if it goes, else on to its place on coin 1's middle and a wait there;
        // the same from its place in the rest cell for hammer 2's zone; on coin 3 the hop onto the landing, walking on out of the
        // zone if it goes, else from coin 3's middle. A way that no longer goes even at no margin, short of the zone's line or
        // the landing's edge, turns back to the place. Its waits: "hammer1" / "hammer2" while the head alone (on a still floor)
        // holds it or there is no room ahead, "coin turn" while the coins do; after BridgeStallBreak s at one place, the Rules'
        // careful model's rule (a stall break). Through: hammer 1's step on its feet in the rest cell, hammer 2's on the landing.
        static float ZoneStart(int i) => Fl(R.HammerAxleZ[i] - R.HammerZoneHalf);
        static float ZoneEnd(int i) => Fl(R.HammerAxleZ[i] + R.HammerZoneHalf);
        static float RestZ => (ZoneEnd(0) + ZoneStart(1)) / 2f;

        // R929: lane q's line (the coins' middle line first, then BridgePitch west, then east), its places, and a coin's place in
        // coinPlaces.
        static float LaneX(int q) => Fl(R.BridgeCoinX) + Across(q, BridgePitch);

        static Vector3 FrontSpot(int q) => new Vector3(LaneX(q), Fl(R.Gallery), Fl(R.J1Z1) - BridgeWaitBack);

        static Vector3 CoinSpot(int coin, int q) => new Vector3(LaneX(q), Fl(R.Gallery), Fl(R.BridgeCoinZ(coin)));

        static int CoinPlace(int coin, int q) => coin * BridgeLanes + q;

        // The lane a careful bot keeps: the one its front place gave it, else (a Run turned careful out on the bridge) the
        // nearest, its line then that lane's.
        static int LaneOf(Bot bot, Vector3 p)
        {
            if (bot.BridgeLane >= 0) return bot.BridgeLane;
            int best = 0;
            for (int q = 1; q < BridgeLanes; q++)
                if (Mathf.Abs(p.x - LaneX(q)) < Mathf.Abs(p.x - LaneX(best))) best = q;
            bot.BridgeLane = best;
            bot.Line = LaneX(best);
            return best;
        }

        // Where a bot waits on J1 while every front place is taken: J1's west and east ends, beside the bridge's railed mouth,
        // clear of the way from the coins' landings to the front.
        static Vector3 J1QueueSpot(Bot bot) =>
            new Vector3((bot.Index % 2 == 0 ? -1f : 1f) * (3.8f + 1.1f * (bot.Index / 2 % 3)), Fl(R.Gallery), Fl(R.J1Z1) - 1.25f - 1.1f * (bot.Index / 6));

        // R929: the gap a bot on the bridge has ahead - 0 J1's edge (on J1), 1 the first seam (on coin 1), 2 the second (on coin
        // 2), 3 the landing's edge (on coin 3), 4 none (on the landing) - by the seams' middles.
        static int GapAhead(Vector3 p) =>
            p.z < R.BridgeZ0 ? 0 : p.z < R.BridgeSeamZ(0) ? 1 : p.z < R.BridgeSeamZ(1) ? 2 : p.z < R.BridgeZ1 ? 3 : 4;

        // The near edge of gap g on the line x: J1's straight north edge, else the north rim of the coin before the gap.
        static double GapNearZ(int gap, double x)
        {
            if (gap <= 0) return R.BridgeZ0;
            double r = R.BridgeCoinDiameter / 2, dx = x - R.BridgeCoinX;
            return R.BridgeCoinZ(gap - 1) + Math.Sqrt(Math.Max(0, r * r - dx * dx));
        }

        static bool Hammer(Bot bot, Node node, Vector3 p, float now, double clock, out Vector3 dir, out bool jump)
        {
            int i = node.Device;
            dir = Vector3.zero;
            jump = false;
            Landed(bot, p, now);
            if (!bot.InAir && bot.Feet && OnTier(bot, R.Gallery) && (i == 0 ? p.z >= ZoneEnd(0) + R.BodyHalf : p.z >= R.LandingZ0 + .4)) return false;
            if (bot.InAir || !bot.Feet)
            {
                dir = Toward(p, new Vector3(bot.Line, p.y, p.z + 2f));   // in a hop, or down: on along its line
                return true;
            }
            float end = i == 0 ? RestZ : Fl(R.LandingZ0) + 1f;
            var rule = Rule(bot, R.BeatBridge);
            if (rule == Policy.Run)
            {
                // On its line before J1's north edge (open only for |x| <= BridgeCrossHalf), then straight on along it.
                bot.Line = BridgeRunLine(bot);
                bool lined = p.z >= R.BridgeZ0 - BridgeWaitBack || Mathf.Abs(p.x - bot.Line) < .3f;
                dir = Toward(p, new Vector3(bot.Line, p.y, lined ? end : Fl(R.J1Z1) - BridgeWaitBack));
                jump = BridgeHop(bot, p, dir, now);
                return true;
            }
            // R929: a careful bot's way set off on ends past the gap or the zone it was for (GoingTo); then it decides again.
            if (bot.Going && p.z > bot.GoingTo) bot.Going = false;
            int gap = GapAhead(p);
            bool broke = bot.BridgeHeldSince >= 0f && now - bot.BridgeHeldSince >= BridgeStallBreak;
            bool sprintPace = bot.Going ? bot.GoSprint : Stamina(bot) >= BridgeSprintStamina;
            double v = sprintPace ? R.SprintSpeed : R.RunSpeed, start = Standing(bot, v) ? Startup : 0;
            double mh = broke ? 0 : HammerMargin(rule), mc = broke ? 0 : CalmMargin(rule);
            string hammer = i == 0 ? "hammer1" : "hammer2";
            if (i == 0)
            {
                if (gap == 0)
                {
                    if (!bot.Going)
                    {
                        // On J1: a front place at its north edge (queued on its ends while all are taken), its lane's; onto coin 1
                        // once the lane's place on coin 1 is free (claimed then) and coin 1 stays calm through the hop.
                        int place = Claim(frontPlaces, 0, BridgeLanes, bot, true);
                        if (place < 0)
                        {
                            Wait(bot, hammer);
                            dir = Hold(p, J1QueueSpot(bot));
                            return true;
                        }
                        bot.BridgeLane = place;
                        var spot = FrontSpot(place);
                        bot.Line = spot.x;
                        if (ToFrontPlace(bot, p, spot, hammer, true, out dir)) return true;
                        string held = !ClaimAt(coinPlaces, CoinPlace(0, place), bot) ? hammer : EdgeHeld(0, spot.x, p.z, clock, v, mc, start);
                        if (held != null)
                        {
                            BridgeWait(bot, held, now);
                            dir = Hold(p, spot);
                            return true;
                        }
                        SetOff(bot, 0, Fl(R.BridgeZ0) + R.BodyHalf, sprintPace, broke);
                    }
                }
                else if (gap == 1)
                {
                    int q = LaneOf(bot, p);
                    if (p.z > R.BridgeZ0 + R.BodyHalf) Free(frontPlaces, bot);
                    var spot = CoinSpot(0, q);
                    if (!bot.Going)
                    {
                        // On coin 1: hammer 1's zone and its seam from where it is (walking on), else from its lane's place on
                        // coin 1's middle; the lane's place in the rest cell claimed only then.
                        string held = ZoneHeld(0, bot.Line, p.z, clock, v, mh, mc, !broke, start)
                                      ?? (ClaimAt(coinPlaces, CoinPlace(1, q), bot) ? null : hammer);
                        if (held != null) return HoldOnCoin(bot, p, spot, held, now, out dir);
                        SetOff(bot, 1, ZoneEnd(0) + R.BodyHalf, sprintPace, broke);
                    }
                    else if (bot.GoingGap == 1 && p.z < ZoneStart(0) - ZoneLineBack)
                    {
                        // On its way, short of the zone: the crossing no longer goes even at no margin - back to its place.
                        string why = ZoneHeld(0, bot.Line, p.z, clock, v, 0, 0, false, 0);
                        if (why != null)
                        {
                            bot.Going = false;
                            return HoldOnCoin(bot, p, spot, why, now, out dir);
                        }
                    }
                }
                if (p.z > ZoneStart(0) + R.BodyHalf) FreeRange(coinPlaces, CoinPlace(0, 0), BridgeLanes, bot);
            }
            else
            {
                int q = LaneOf(bot, p);
                if (gap <= 2)
                {
                    if (!bot.Going)
                    {
                        // In the rest cell: its lane's place on coin 2's middle (claimed before hammer 1's zone; without one, where
                        // it stands across the cell), and over hammer 2's zone and its seam once they go and its lane's place on
                        // coin 3's middle is free (claimed only then).
                        bool mine = ClaimAt(coinPlaces, CoinPlace(1, q), bot);
                        var spot = mine ? CoinSpot(1, q) : new Vector3(Mathf.Clamp(p.x, LaneX(1), LaneX(2)), p.y, RestZ);
                        bot.Line = spot.x;
                        if (ToFrontPlace(bot, p, spot, hammer, true, out dir)) return true;
                        string held = ZoneHeld(1, bot.Line, p.z, clock, v, mh, mc, !broke, start)
                                      ?? (ClaimAt(coinPlaces, CoinPlace(2, q), bot) ? null : hammer);
                        if (held != null)
                        {
                            BridgeWait(bot, held, now);
                            dir = Hold(p, spot);
                            return true;
                        }
                        SetOff(bot, 2, ZoneEnd(1) + R.BodyHalf, sprintPace, broke);
                    }
                    else if (bot.GoingGap == 2 && p.z < ZoneStart(1) - ZoneLineBack)
                    {
                        string why = ZoneHeld(1, bot.Line, p.z, clock, v, 0, 0, false, 0);
                        if (why != null)
                        {
                            bot.Going = false;
                            BridgeWait(bot, why, now);
                            dir = Hold(p, CoinSpot(1, q));
                            return true;
                        }
                    }
                    if (p.z > ZoneStart(1) + R.BodyHalf) FreeRange(coinPlaces, CoinPlace(1, 0), BridgeLanes, bot);
                }
                else if (gap == 3)
                {
                    FreeRange(coinPlaces, CoinPlace(1, 0), BridgeLanes, bot);
                    var spot = CoinSpot(2, q);
                    if (!bot.Going)
                    {
                        // On coin 3, out of the zone: the hop onto the landing from where it is (walking on), else from its lane's
                        // place on coin 3's middle.
                        string held = EdgeHeld(3, bot.Line, p.z, clock, v, mc, start);
                        if (held != null) return HoldOnCoin(bot, p, spot, held, now, out dir);
                        SetOff(bot, 3, Fl(R.BridgeZ1) + R.BodyHalf, sprintPace, broke);
                    }
                    else if (bot.GoingGap == 3 && p.z < GapNearZ(3, bot.Line) - EdgeLineBack)
                    {
                        string why = EdgeHeld(3, bot.Line, p.z, clock, v, 0, 0);
                        if (why != null)
                        {
                            bot.Going = false;
                            return HoldOnCoin(bot, p, spot, why, now, out dir);
                        }
                    }
                }
                if (p.z > R.BridgeZ1) Free(coinPlaces, bot);
            }
            dir = Toward(p, new Vector3(bot.Line, p.y, end));
            jump = BridgeHop(bot, p, dir, now);
            return true;
        }

        // R929: a careful bot set off over gap g, its way ending past `to`, at the sprint or not; a stall break if it went on the
        // break's rule.
        static void SetOff(Bot bot, int gap, double to, bool sprint, bool broke)
        {
            bot.Going = true;
            bot.GoingGap = gap;
            bot.GoingTo = Fl(to);
            bot.GoSprint = sprint;
            if (broke) bot.BridgeBreaks++;
            bot.BridgeHeldSince = -1f;
        }

        // A careful bot waiting at a bridge place: a wait of its kind, the stall clock running (BridgeStallBreak).
        static void BridgeWait(Bot bot, string kind, float now)
        {
            Wait(bot, kind);
            if (bot.BridgeHeldSince < 0f) bot.BridgeHeldSince = now;
        }

        // A careful bot held on a coin: on to its lane's place on the coin's middle (not a wait), there a wait of `kind`.
        static bool HoldOnCoin(Bot bot, Vector3 p, Vector3 spot, string kind, float now, out Vector3 dir)
        {
            if (Flat(spot - p).magnitude > .35f)
            {
                dir = Toward(p, spot);
                return true;
            }
            BridgeWait(bot, kind, now);
            dir = Hold(p, spot);
            return true;
        }

        // R929: a body walking north on the line x at v (its top speed) from z0, from clock t: the seconds to each of `marks`
        // (ascending; 0 for those it is past) - on a coin its move cancels the coin's carry across the way first and goes on at
        // what is left of v, the carry along the way added (AgainstCarry), the carry the coin's turn at the moment the body is
        // there (BridgeCoinCarryX/Z at the clock); on J1, in a gap or on the landing at v; 0.1 m steps. False where a coin would
        // carry it sideways faster than v (it could not hold its line: swept round with the coin).
        static bool BridgeWalk(double x, double z0, double t, double v, double[] marks, double[] seconds)
        {
            int k = 0;
            while (k < marks.Length && marks[k] <= z0 + 1e-9) seconds[k++] = 0;
            double s = 0, z = z0, last = marks[marks.Length - 1];
            for (int guard = 0; k < marks.Length && z < last - 1e-9 && guard < 10000; guard++)
            {
                double dz = Math.Min(.1, last - z), at = z + dz / 2, u = v;
                int coin = R.BridgeCoinAt(x, at);
                if (coin >= 0)
                {
                    double across = R.BridgeCoinCarryX(coin, x, at, t + s), along = R.BridgeCoinCarryZ(coin, x, at, t + s);
                    if (Math.Abs(across) > v) return false;
                    u = Math.Sqrt(v * v - across * across) + along;
                }
                s += dz / Math.Max(.3, u);
                z += dz;
                while (k < marks.Length && marks[k] <= z + 1e-9) seconds[k++] = s;
            }
            while (k < marks.Length) seconds[k++] = s;
            return true;
        }

        // R929: whether the coins either side of gap g keep their rims at most BridgeCalmRim through a hop over it whose body's
        // front meets the near edge at t, at v (BridgeHopLong at v), m either side: both (BridgeSeamCalmFor at a seam;
        // BridgeCoinCalmFor at an edge - the coin past J1's, the one before the landing's) or, without `both` (the stall break's
        // rule, the Rules' careful model's), at a seam only the one it lands on.
        static bool HopCalm(int gap, double t, double v, double m, bool both)
        {
            double need = R.BridgeHopLong / v + 2 * m, from = t - m;
            if (gap <= 0) return R.BridgeCoinCalmFor(0, from, R.BridgeCalmRim) >= need;
            if (gap >= 3) return R.BridgeCoinCalmFor(R.BridgeCoinCount - 1, from, R.BridgeCalmRim) >= need;
            return (both ? R.BridgeSeamCalmFor(gap - 1, from, R.BridgeCalmRim) : R.BridgeCoinCalmFor(gap, from, R.BridgeCalmRim)) >= need;
        }

        // Whether hammer i's head stays off a pass the hips start at `at` and walk in `cross` s: up m and more when they come
        // (HammerSinceClear), still up for the way through and m more (HammerClearFor).
        static bool HammerLets(int i, double at, double cross, double m) => R.HammerSinceClear(i, at) >= m && R.HammerClearFor(i, at) >= cross + m;

        static readonly double[] zoneMarks = new double[4], zoneSeconds = new double[4], edgeMarks = new double[2], edgeSeconds = new double[2];

        // R929: why a careful bot on the line x at z (on coin i, short of hammer i's zone) that sets off `start` s from t at v does
        // not go over the zone and its seam on to the next coin's middle (null: it goes), mh either side of the pass under the
        // head (the hips within HammerPassLong / 2 of the axle: the head's reach and the body) and mc either side of the seam's hop:
        // "hammer1" / "hammer2" while the head alone would not let the pass through on a still floor; "coin turn" while the
        // coins would - their carry slowing the way past the clear window or sweeping the body off its line - or would not stay
        // calm through the seam's hop (HopCalm: both, or without `both` the one it lands on).
        static string ZoneHeld(int i, double x, double z, double t, double v, double mh, double mc, bool both, double start)
        {
            double half = R.HammerPassLong / 2, z0 = R.HammerAxleZ[i] - half, z1 = R.HammerAxleZ[i] + half, go = t + start;
            if (!HammerLets(i, go + Math.Max(0, z0 - z) / v, (z1 - Math.Max(z, z0)) / v, mh)) return i == 0 ? "hammer1" : "hammer2";
            zoneMarks[0] = z0;
            zoneMarks[1] = GapNearZ(i + 1, x) - R.BodyHalf;
            zoneMarks[2] = z1;
            zoneMarks[3] = R.BridgeCoinZ(i + 1);
            if (!BridgeWalk(x, z, go, v, zoneMarks, zoneSeconds) || !HammerLets(i, go + zoneSeconds[0], zoneSeconds[2] - zoneSeconds[0], mh)) return CoinTurn;
            return HopCalm(i + 1, go + zoneSeconds[1], v, mc, both) ? null : CoinTurn;
        }

        // R929: why a careful bot on the line x at z, short of gap g (J1's edge: 0, the landing's: 3), that sets off `start` s from
        // t at v does not hop it (null: it does): "coin turn" while the coin beyond J1's edge or before the landing's would not
        // stay calm through the hop (HopCalm, m either side), or would sweep the body off its line on the way - on to coin 1's
        // middle, up to the edge on coin 3.
        static string EdgeHeld(int gap, double x, double z, double t, double v, double m, double start)
        {
            edgeMarks[0] = GapNearZ(gap, x) - R.BodyHalf;
            edgeMarks[1] = gap <= 0 ? R.BridgeCoinZ(0) : R.BridgeZ1 + R.BodyHalf;
            if (!BridgeWalk(x, z, t + start, v, edgeMarks, edgeSeconds)) return CoinTurn;
            return HopCalm(gap, t + start + edgeSeconds[0], v, m, true) ? null : CoinTurn;
        }

        // A hop over the gap ahead on the bridge: on its feet, on its way north, once within TakeoffEdge of the gap's near edge -
        // J1's straight north edge, or the north rim of the coin it stands on at its x (a seam, or the landing's edge after coin 3).
        static bool BridgeHop(Bot bot, Vector3 p, Vector3 dir, float now)
        {
            if (!bot.Feet || bot.InAir || dir.z < .5f || now - bot.SettledOn < .15f || now - bot.LastJump < .6f) return false;
            float edge;
            if (p.z < R.BridgeZ0) edge = Fl(R.BridgeZ0);
            else
            {
                int coin = R.BridgeCoinAt(p.x, p.z);
                if (coin < 0) return false;
                float r = Fl(R.BridgeCoinDiameter) / 2f, dx = p.x - Fl(R.BridgeCoinX);
                edge = Fl(R.BridgeCoinZ(coin)) + Mathf.Sqrt(Mathf.Max(0f, r * r - dx * dx));
            }
            if (edge - p.z > TakeoffEdge) return false;
            bot.InAir = true;
            bot.TakeoffTime = now;
            bot.BridgeHops++;
            return true;
        }

        // ---- V13 the climb face (spec v3 5's Climb; R928: five files; R929: 7 rows of drawers, 5.6 m): a foot of its own
        // (ChooseSlot), there Grab held and into the face once its rule says so (ReadyAt; the Run at once), on the wall the same
        // input until it stands on the roof's apron (the Sprint lunging too), and after a drop onto the landing the same again.
        // The pawn does the climbing; the bot only reads it (Climbing, ToppingOut) and records each latch (Latched, EndClimb).
        static bool ClimbFace(Bot bot, Vector3 p, float now, double clock, out Vector3 dir, out bool jump)
        {
            dir = Vector3.zero;
            jump = false;
            bool wall = PawnClimbing(bot), topping = PawnToppingOut(bot);
            var rule = Rule(bot, R.BeatClimb);
            // Through: on its feet on the roof.
            if (!wall && !topping && bot.Feet && OnTier(bot, R.Roof) && p.z > R.FaceZ)
            {
                if (bot.Stage == ClimbStage.Wall || bot.Stage == ClimbStage.Top) EndClimb(bot, "top", p, now);
                bot.Stage = ClimbStage.None;
                ReleaseClimb(bot);
                return false;
            }
            if (wall || topping)
            {
                if (bot.Stage != ClimbStage.Wall && bot.Stage != ClimbStage.Top) Latched(bot, p, now, clock);
                if (topping) bot.Stage = ClimbStage.Top;
                bot.ClimbPeak = Mathf.Max(bot.ClimbPeak, p.y);
                bot.OffWallAt = -99f;
                // Past the face's middle its foot is free for the next climber.
                if (topping || p.y > ClimbFreeY) ReleaseClimb(bot);
                bot.Grab = true;
                dir = Vector3.forward;   // into the face: the wall reads it as up
                if (rule == Policy.Sprint && !topping) jump = Lunge(bot, p, now);
                return true;
            }
            if (bot.Stage == ClimbStage.Wall || bot.Stage == ClimbStage.Top)
            {
                // Off the wall short of the roof: judged once it stands again (on the roof it is through, above), or after a while -
                // R929: after a punch PunchLanding s, so a knockdown where it comes down is the try's (PunchLanded).
                if (bot.OffWallAt < bot.LatchedAt) bot.OffWallAt = now;
                float judge = bot.PunchedAt >= bot.LatchedAt ? PunchLanding : OffWallJudge;
                if (!bot.Feet && now - bot.OffWallAt < judge) return true;
                // R927's first runs: two blind latches beside a drawer that was out lost the face at once and RagdollPawn's
                // top-out took them onto the landing they stood on (0.13 m up, 0.47 s) - "lost the face", not a failed top-out.
                string outcome = bot.PunchedAt >= bot.LatchedAt ? "punched" : Stamina(bot) <= .02f ? "dry"
                               : bot.ClimbPeak >= R.FaceTop - TopReach ? "topout failed"
                               : bot.Stage == ClimbStage.Top ? "lost the face" : "let go";
                EndClimb(bot, outcome, p, now);
                bot.Stage = ClimbStage.Off;
                bot.Going = false;
                ReleaseClimb(bot);
            }
            // Down after a punch, or in the air: no input until it stands on the landing again.
            if (!bot.Feet) return true;
            if (bot.Stage == ClimbStage.Off) bot.Stage = ClimbStage.None;
            if (bot.Foot < 0)
            {
                int slot = ChooseSlot(bot, p, clock, rule);
                if (slot < 0)
                {
                    // All ten feet are taken: queued on the landing, out of the climbers' way.
                    bot.Stage = ClimbStage.Foot;
                    Wait(bot, "climb");
                    dir = Hold(p, QueueSpot(bot));
                    return true;
                }
                bot.Foot = slot;
                climbSlots[slot] = bot;
            }
            int file = bot.Foot / 2;
            var foot = FootSpot(bot.Foot);
            if (!bot.Going)
            {
                bot.Stage = ClimbStage.Foot;
                if (Flat(foot - p).magnitude > .35f)
                {
                    dir = Toward(p, foot);
                    return true;
                }
                if (Stamina(bot) * R.StaminaSeconds < StaminaNeed(bot, rule) || !ReadyAt(bot, file, clock, rule))
                {
                    Wait(bot, "climb");
                    dir = Hold(p, foot);
                    return true;
                }
                bot.Going = true;
                bot.GoingAt = now;
                bot.Stage = ClimbStage.Latch;
            }
            if (now - bot.GoingAt > LatchTimeout)
            {
                // Never took hold (the climb's cooldown after a let-go, a body in the way): back to the foot, decide again.
                bot.LatchMisses++;
                bot.Going = false;
                dir = Toward(p, foot);
                return true;
            }
            bot.Grab = true;
            dir = Vector3.forward;
            return true;
        }

        // Whether the bot's rule takes hold on file f at `t` (the stamina aside): the Run always; R929: the others while a climb
        // from a latch LatchLag later meets no punch, their LatchMargin either side (ClimbPathClear at their climb; the Sprint's
        // ClimbSpanClear) - where their piece's climb ever finds one (LatchSafe; else at once).
        static bool ReadyAt(Bot bot, int f, double t, Policy rule)
        {
            if (rule == Policy.Run || !bot.LatchSafe) return true;
            return PathClear(bot, f, t + LatchLag, bot.LatchMargin);
        }

        // R929: a climb up file f latched at t meets no punch, m either side: ClimbPathClear at the bot's climb, the Sprint's from
        // its lunging climb's way into each row to its plain climb's way out (ClimbSpanClear).
        static bool PathClear(Bot bot, int f, double t, double m)
        {
            double slow = ClimbSpeed(bot), fast = LungeClimbSpeed(bot);
            return fast > slow ? ClimbSpanClear(f, t, slow, fast, m) : R.ClimbPathClear(f, t, slow, m);
        }

        // R929: whether a climb up file f latched at t meets no punch, m either side of each out stroke (ClimbOut from
        // ClimbCellPunchAt in its slot), its body over row r from its way in at `fast` (ClimbRowEnters) to its way out at `slow`
        // (ClimbRowLeaves): RoyalVaultRules.ClimbPathClear when the two are one speed. A row's span is under a slot long, so the
        // slots either side of t's hold every punch it can meet.
        static bool ClimbSpanClear(int f, double t, double slow, double fast, double m)
        {
            for (int r = 0; r < R.ClimbRows; r++)
            {
                double a = t + R.ClimbRowEnters(r, fast) - m, b = t + R.ClimbRowLeaves(r, slow) + m;
                long n = R.ClimbCellSlotIndex(f, r, t);
                double s0 = t - R.ClimbCellSlotTime(f, r, t);
                for (long j = -1; j <= 1; j++)
                {
                    double punch = s0 + j * R.ClimbCellSlot + R.ClimbCellPunchAt(f, r, n + j);
                    if (punch < b && punch + R.ClimbOut > a) return false;
                }
            }
            return true;
        }

        // R929: seconds from t to the bot's first clear latch on file f (0 if it is clear now; ClimbCellSlot at the most): the
        // Rules' ClimbClearIn at its climb, the Sprint's then stepped on 0.05 s at a time to its span's.
        static double ClearIn(Bot bot, int f, double t, double m)
        {
            double slow = ClimbSpeed(bot), fast = LungeClimbSpeed(bot), w = R.ClimbClearIn(f, t, slow, m);
            if (fast <= slow) return Math.Min(w, R.ClimbCellSlot);
            for (; w < R.ClimbCellSlot; w += .05)
                if (ClimbSpanClear(f, t + w, slow, fast, m)) return w;
            return R.ClimbCellSlot;
        }

        // The free foot the bot gets going from soonest: the Run's the nearest; the others' the one whose file next lets them take
        // hold soonest after the walk there (NextReady). -1: all taken.
        static int ChooseSlot(Bot bot, Vector3 p, double clock, Policy rule)
        {
            int best = -1;
            double soonest = double.MaxValue;
            for (int s = 0; s < climbSlots.Length; s++)
            {
                if (climbSlots[s] != null && climbSlots[s] != bot) continue;
                double walk = Flat(FootSpot(s) - p).magnitude / R.RunSpeed;
                double at = rule == Policy.Run ? walk : NextReady(bot, s / 2, clock + walk + Startup, rule) - clock;
                if (at < soonest) { soonest = at; best = s; }
            }
            return best;
        }

        // R929: the first moment from `from` at which the bot's rule takes hold on file f (ClearIn for a latch LatchLag later).
        static double NextReady(Bot bot, int f, double from, Policy rule) =>
            rule == Policy.Run || !bot.LatchSafe ? from : from + ClearIn(bot, f, from + LatchLag, bot.LatchMargin);

        // Foot `slot`: file slot / 2, the side slot % 2 (0 the west foot) of its pair, FootPair apart about the file's middle - an
        // outer file's pair moved in until its outer foot stands FootInset inside the face's side (R928: the files at x -4..4 put
        // the feet at -4.4, -3.6 | -2.4, -1.6 | -0.4, 0.4 | 1.6, 2.4 | 3.6, 4.4, each in its own file) - the hips FootBack off
        // the face's front.
        static Vector3 FootSpot(int slot)
        {
            float half = FootPair * .5f, lo = Fl(R.FaceX0) + FootInset + half, hi = Fl(R.FaceX1) - FootInset - half;
            float middle = Mathf.Clamp(Fl(R.ClimbFileX(slot / 2)), lo, hi);
            return new Vector3(middle + (slot % 2 == 0 ? -half : half), Fl(R.Gallery), Fl(R.ClimbFaceFrontZ) - FootBack);
        }

        // R928: where a bot waits while every foot is taken - the landing's west and east ends (railed), one place a bot, clear
        // of the way from the bridge's arrivals to the feet.
        static Vector3 QueueSpot(Bot bot)
        {
            float side = bot.Index % 2 == 0 ? -1f : 1f, x = Fl(R.LandingX1) - .8f - (bot.Index / 2 % 2);
            return new Vector3(side * x, Fl(R.Gallery), Fl(R.LandingZ0) + 1.15f + .9f * (bot.Index / 4));
        }

        static void ReleaseClimb(Bot bot)
        {
            if (bot.Foot >= 0 && bot.Foot < climbSlots.Length && climbSlots[bot.Foot] == bot) climbSlots[bot.Foot] = null;
            bot.Foot = -1;
        }

        // The Sprint's lunge (the jump on the wall: up lungeHeight at once for lungeStamina): when the pawn is not lunging and its
        // cooldown is out, the lip more than half a lunge away, and the stamina covering the lunge (with its climbing drain) and the
        // rest of the climb with LungeSpare s to spare.
        static bool Lunge(Bot bot, Vector3 p, float now)
        {
            if (PawnLunging(bot) || now - bot.LastLunge < lungeTime + lungeCooldown + .05f) return false;
            double left = Math.Max(0, R.FaceTop - ClimbChest - p.y);
            if (left < lungeHeight * .5) return false;
            double rest = Math.Max(0, left - lungeHeight) / (R.ClimbUpSpeed * bot.ClimbScale);
            if (Stamina(bot) * R.StaminaSeconds < lungeStamina + lungeTime + rest + LungeSpare) return false;
            bot.LastLunge = now;
            return true;
        }

        // The pawn has taken hold: a new try on the face, and what the latch met - R929: the file's lamp (ClimbFileCue, judged
        // for a pawn), whether its own climb from here meets no punch and how long such a start stayed clear (no margin).
        static void Latched(Bot bot, Vector3 p, float now, double clock)
        {
            bot.Stage = ClimbStage.Wall;
            bot.ClimbTries++;
            bot.LatchedAt = now;
            bot.OffWallAt = -99f;
            bot.PunchRow = -1;
            int file = R.ClimbFileAt(p.x);
            bot.LatchFile = file >= 0 ? file : bot.Foot >= 0 ? bot.Foot / 2 : 0;
            bot.LatchLamp = R.ClimbFileCue(bot.LatchFile, clock);
            bot.LatchClearFor = R.ClimbClearFor(bot.LatchFile, clock, ClimbSpeed(bot), 0);
            bot.LatchWasSafe = R.ClimbPathClear(bot.LatchFile, clock, ClimbSpeed(bot), 0);
            bot.LatchStamina = Stamina(bot);
            bot.LatchLunges = PawnLunges(bot);
            bot.LatchY = p.y;
            bot.LatchX = p.x;
            bot.ClimbPeak = p.y;
            bot.Going = false;
        }

        // A latch ended: a climbs.csv row and the report's record; a climb that reached the top keeps its seconds and its stamina
        // at the latch and (R929) at the top; a punched one the row it was punched from and whether its drop floored it.
        static void EndClimb(Bot bot, string outcome, Vector3 p, float now)
        {
            float seconds = now - bot.LatchedAt, height = bot.ClimbPeak - bot.LatchY, top = float.NaN;
            int lunges = lungesInfo != null ? Math.Max(0, PawnLunges(bot) - bot.LatchLunges) : -1;
            if (lunges > 0) bot.Lunges += lunges;
            if (outcome == "top")
            {
                bot.ClimbSeconds = seconds;
                bot.ClimbStamina = bot.LatchStamina;
                bot.TopStamina = top = Stamina(bot);
            }
            if (outcome == "topout failed") bot.TopoutFails++;
            bool punched = bot.PunchedAt >= bot.LatchedAt, down = punched && bot.PunchDownAt >= bot.PunchedAt;
            int row = punched ? bot.PunchRow : -1;
            climbs.Add(new ClimbTry
            {
                Run = run, Bot = bot.Index, Try = bot.ClimbTries, File = bot.LatchFile, Lunges = lunges, Policy = bot.Policy, Piece = bot.Piece,
                Outcome = outcome, Lamp = bot.LatchLamp, Safe = bot.LatchWasSafe, At = bot.LatchedAt - bot.Started, Seconds = seconds,
                Stamina = bot.LatchStamina, Height = height, ClearFor = bot.LatchClearFor, PunchRow = row, TopStamina = top, LandingDown = down,
            });
            climbRows.Append(string.Join(",", ProbeName, run + 1, bot.Index + 1, bot.Policy, bot.Piece, bot.ClimbTries, bot.LatchFile,
                                         F(bot.LatchedAt - bot.Started), bot.LatchLamp, D(bot.LatchClearFor, "0.###"), bot.LatchWasSafe ? 1 : 0,
                                         F(bot.LatchStamina), outcome, F(seconds), F(height), lunges, F(bot.LatchX), row, F(top), down ? 1 : 0)).Append('\n');
        }

        // R929: a punch's drop floored the climber where it came down: a knockdown of the climb's (the device "punch", kind "punch
        // landing"), counted at the climb's beat and for its give-up rule.
        static void PunchLanded(Bot bot, float now)
        {
            bot.PunchDownAt = now;
            bot.PunchDowns++;
            bot.Downs++;
            Count(bot.DownsBy, "punch");
            bot.DownLog.Add(new KeyValuePair<string, float>("punch landing", now));
            if (bot.Visit != null) bot.Visit.Downs++;
            Count(bot.DownsAt, R.BeatClimb);
            GiveUp(bot, R.BeatClimb);
        }

        // ---- F the roof's gauntlet (spec v6 4, R928): cell by cell from the apron, a drawer's cell (V08) or a jet's (V21) each,
        // between railed joints. The Run walks its line straight on, blind. The others hold a place in the joint before the cell
        // (JointSpot; the first joint's queue on the apron) and cross the cell straight on along their place's line once CellGoes
        // says the device leaves them through at their pace, RoofMargin either side, and a place in the joint after it is theirs
        // (claimed only then); the place they leave is the next bot's once their body is out of its joint. Knocked back out of
        // its joint, a bot decides again. Through: its hips at the next joint's middle.
        static float JointZ0(int j) => Fl(R.GauntletZ0 - R.RoofJoint + j * (R.RoofCellLong + R.RoofJoint));   // 103, 107, .. 123
        static float JointMiddle(int j) => JointZ0(j) + Fl(R.RoofJoint) / 2f;

        static float JointPlaceX(int j, int q)
        {
            if (j < R.RoofCellCount && R.RoofCellWind[j])
                return Fl(R.RoofWalkX) + R.RoofCellSide[j] * (Fl(R.RoofWalkHalf) - JetHug - JetPitch * q);
            return Fl(R.RoofWalkX) + Across(q, JointPitch);
        }

        static Vector3 JointSpot(int j, int q) => new Vector3(JointPlaceX(j, q), Fl(R.Roof), JointMiddle(j));

        // Where a bot waits on the apron while every place in the first joint is taken: two rows of six across it, off the climb
        // face's lip (the roof probe spawns its bots there too).
        static Vector3 ApronQueueSpot(int index) =>
            new Vector3(Fl(R.ApronX0) + .75f + 1.7f * (index % 6), Fl(R.Roof), Fl(R.ApronZ0) + .95f + .85f * (index / 6 % 2));

        static void FreeJoint(Bot bot, int j) => FreeRange(jointPlaces, j * JointPlaces, JointPlaces, bot);

        // The drawer or the jet of cell c.
        static int DrawerOf(int c) => Array.IndexOf(R.DrawerCell, c);
        static int WindOf(int c) => Array.IndexOf(R.WindCell, c);

        static bool Cell(Bot bot, Node node, Vector3 p, double clock, out Vector3 dir)
        {
            int c = node.Device;
            float next = JointMiddle(c + 1);
            dir = Vector3.zero;
            if (p.z >= next - .2f && bot.Feet && OnTier(bot, R.Roof)) return false;
            var rule = Rule(bot, R.BeatRoof);
            string kind = R.RoofCellWind[c] ? "wind" : "drawer";
            if (rule == Policy.Run)
            {
                // On its line on the apron before the walk (railed beside it), then straight on along it.
                float line = RoofRunLine(bot);
                bool lined = p.z >= R.ApronZ1 - .4 || Mathf.Abs(p.x - line) < .3f;
                dir = Toward(p, new Vector3(line, p.y, lined ? next + .5f : Fl(R.ApronZ1) - .4f));
                return true;
            }
            if (bot.Going && p.z < JointMiddle(c) - .6f && bot.Feet) bot.Going = false;   // knocked back out of its joint: decide again
            if (!bot.Going)
            {
                int first = c * JointPlaces, place = Claim(jointPlaces, first, JointPlaces, bot, true);
                if (place < 0)
                {
                    // Every place in the joint taken: on the apron its own place there; in a joint (come in without a place) where it
                    // stands, on the joint's middle line.
                    Wait(bot, kind);
                    dir = p.z < JointZ0(c) ? Hold(p, ApronQueueSpot(bot.Index)) : HoldTight(p, new Vector3(p.x, p.y, JointMiddle(c)));
                    return true;
                }
                var spot = JointSpot(c, place - first);
                var off = Flat(spot - p);
                if (Mathf.Abs(off.x) > .3f || Mathf.Abs(off.z) > .4f)
                {
                    // Onto its place first - along the joint, never into a cell; shuffling up there is a wait.
                    if (off.magnitude < QueueNear) Wait(bot, kind);
                    dir = HoldTight(p, spot);
                    return true;
                }
                double v = Pace(bot, rule);
                if (!CellGoes(c, spot.x, p.z, clock, v, RoofMargin(rule), Standing(bot, v) ? Startup : 0)
                    || Claim(jointPlaces, (c + 1) * JointPlaces, JointPlaces, bot, false) < 0)
                {
                    Wait(bot, kind);
                    dir = HoldTight(p, spot);
                    return true;
                }
                bot.Going = true;
                bot.Line = spot.x;
            }
            if (p.z > JointZ0(c) + Fl(R.RoofJoint) + R.BodyHalf) FreeJoint(bot, c);
            dir = ToStop(p, new Vector3(bot.Line, p.y, next));
            return true;
        }

        // Whether a body at z on the line x that sets off `start` s from t at v passes cell c's device with m to spare either
        // way: a drawer's reach stays off its line from m before its body meets the drawer's stretch (DrawerPassLong about the
        // drawer) to m after it leaves it - DrawerSafeToCross for a walker that much slower, from m before; a jet stays calm
        // from m before its body steps into the box (WindPassLong about the cell) to m after it is out - WindSafeToCross the same
        // way. A body already in the stretch counts what is left of it.
        static bool CellGoes(int c, double x, double z, double t, double v, double m, double start)
        {
            if (R.RoofCellWind[c])
            {
                int jet = WindOf(c);
                double from = R.WindZ0(jet) - R.BodyHalf, at = t + start + Math.Max(0, from - z) / v;
                double cross = Math.Max(0, R.WindPassLong - Math.Max(0, z - from)) / v;
                return R.WindSafeToCross(jet, at - m, R.WindPassLong / Math.Max(1e-3, cross + 2 * m));
            }
            int drawer = DrawerOf(c);
            double z0 = R.DrawerZ[drawer] - R.DrawerPassLong / 2, at2 = t + start + Math.Max(0, z0 - z) / v;
            double cross2 = Math.Max(0, R.DrawerPassLong - Math.Max(0, z - z0)) / v;
            return R.DrawerSafeToCross(drawer, x, at2 - m, R.DrawerPassLong / Math.Max(1e-3, cross2 + 2 * m));
        }

        // ---- G the drop off the walk's open north edge onto the terrace (R928, Roof - Terrace down): the Run walks off on its
        // line at once; the others from their place in the last joint once no other bot stands on the terrace where they will
        // come down (Below). Walked off, not jumped (a jump would add its height to the fall), on toward the terrace in the air.
        // Through: on its feet on the terrace.
        static bool Drop(Bot bot, Vector3 p, out Vector3 dir)
        {
            dir = Vector3.zero;
            if (p.z > R.RoofZ1 && bot.Feet && OnTier(bot, R.Terrace)) return false;
            var rule = Rule(bot, R.BeatRoof);
            if (rule == Policy.Run) bot.Line = RoofRunLine(bot);
            else if (!bot.Going && p.z < R.RoofZ1 && bot.Feet && OnTier(bot, R.Roof))
            {
                int j = Joints - 1, first = j * JointPlaces, place = Claim(jointPlaces, first, JointPlaces, bot, true);
                var spot = place >= 0 ? JointSpot(j, place - first) : new Vector3(p.x, p.y, JointMiddle(j));
                var off = Flat(spot - p);
                if (Mathf.Abs(off.x) > .3f || Mathf.Abs(off.z) > .4f)
                {
                    if (off.magnitude < QueueNear) Wait(bot, "drop");
                    dir = HoldTight(p, spot);
                    return true;
                }
                if (Below(bot, new Vector3(spot.x, Fl(R.Terrace), Fl(R.RoofZ1) + DropOn)))
                {
                    Wait(bot, "drop");
                    dir = HoldTight(p, spot);
                    return true;
                }
                bot.Going = true;
                bot.Line = spot.x;
            }
            if (p.z > R.RoofZ1 + R.BodyHalf) Free(jointPlaces, bot);
            dir = Toward(p, new Vector3(bot.Line, p.y, Fl(R.RoofZ1) + 2.5f));
            return true;
        }

        // Another bot standing on the terrace within DropClear of `at` (where a bot off the walk comes down).
        static bool Below(Bot self, Vector3 at)
        {
            foreach (var other in bots)
            {
                if (other == self || Vacant(other) || other.Hips == null) continue;
                var q = Local(other.Hips.position);
                if (q.z <= R.RoofZ1 || q.y < at.y - .5f || q.y > at.y + 1.5f) continue;
                if (Flat(q - at).magnitude < DropClear) return true;
            }
            return false;
        }

        // ---- H the great scales (V22, spec v6 5, R928). A column (ChooseColumn: the Run the nearer; the others the one fewer bots
        // are making for), single file on its line: a place at its lip on the terrace (ScaleSlots of them; more queue behind,
        // ScaleQueueSpot), a place on its south pan, one on its north pan, then the mint landing - each claimed before the hop onto
        // it and held until the bot stands on the floor after it. The bot on a floor's first place hops on - the Run as it comes,
        // the others when ScaleHopAhead says the hop carries onto the next top where it will stand as the feet come down (the
        // scales' state stepped on by the Rules), with RiseMargin of rise to spare (after ScaleStallBreak s of waiting there, at
        // no margin and, with the stamina, at a sprint) - running RunUp to the edge and jumping within TakeoffEdge of it; else it
        // waits there, a stall while it is first in line (Stall). Pushed onto the other column's pan, it goes on from that column.
        // Through: standing on the mint landing.
        static float ScaleLine(int column) => R.ScalePanCentreX(column);

        // Floor f of a column - -1 the terrace, 0 its south pan, 1 its north pan, 2 the mint landing - and its far edge on the line
        // x (the near side of the gap after it).
        static float FarEdge(int column, int floor, float x)
        {
            if (floor < 0) return Fl(R.ChasmZ0);
            float d = x - ScaleLine(column), r = Fl(R.ScalePanRadius);
            return Fl(floor == 0 ? R.ScaleSouthZ : R.ScaleNorthZ) + Mathf.Sqrt(Mathf.Max(0f, r * r - d * d));
        }

        // Where a floor's places start in scalePlaces (ScaleSlots each: the west column's lip, south pan, north pan, the east's).
        static int ScaleTable(int column, int floor) => ((column > 0 ? 1 : 0) * 3 + floor + 1) * ScaleSlots;

        // Place q of a column's floor: on its line, RunUp short of the floor's far edge, ScaleFile further back each.
        static Vector3 ScaleSpot(int column, int floor, int q)
        {
            float line = ScaleLine(column);
            return new Vector3(line, Fl(R.Terrace), FarEdge(column, floor, line) - RunUp - ScaleFile * q);
        }

        // Where a bot waits on the terrace while its column's lip places are taken: four rows of three behind them.
        static Vector3 ScaleQueueSpot(int column, Bot bot) =>
            new Vector3(ScaleLine(column) + (bot.Index % 3 - 1) * .9f, Fl(R.Terrace), Fl(R.ChasmZ0) - RunUp - ScaleFile * ScaleSlots - .9f * (1 + bot.Index / 3));

        // The floor of the scales the hips stand over (column: whose pan it is): -1 the terrace, 0 / 1 a south / north pan, 2 the
        // mint landing, -2 a gap.
        static int ScaleFloorAt(Vector3 p, out int column)
        {
            column = p.x < 0f ? R.ScaleWest : R.ScaleEast;
            if (p.z < R.ChasmZ0 + .05) return -1;
            if (p.z > R.ChasmZ1 - .05) return 2;
            for (int c = R.ScaleWest; c <= R.ScaleEast; c += 2)
                for (int row = R.ScaleSouth; row <= R.ScaleNorth; row += 2)
                    if (R.ScaleOverPan(c, row, p.x, p.z))
                    {
                        column = c;
                        return row < 0 ? 0 : 1;
                    }
            return -2;
        }

        // A floor's row on the scales (the terrace and the mint landing: 0, no pan).
        static int ScaleRow(int floor) => floor == 0 ? R.ScaleSouth : floor == 1 ? R.ScaleNorth : 0;

        static bool Scales(Bot bot, Vector3 p, float now, double clock, out Vector3 dir, out bool jump)
        {
            dir = Vector3.zero;
            jump = false;
            Landed(bot, p, now);
            if (!bot.InAir && bot.Feet && OnTier(bot, R.Terrace) && p.z >= R.ChasmZ1 + R.BodyHalf) return false;
            var rule = Rule(bot, R.BeatScales);
            if (bot.ScaleCol == 0) bot.ScaleCol = ChooseColumn(bot, p, rule);
            if (bot.InAir || !bot.Feet)
            {
                StallEnd(bot);
                dir = Toward(p, new Vector3(ScaleLine(bot.ScaleCol), p.y, p.z + 2f));   // in a hop, or down: on along the line
                return true;
            }
            int floor = ScaleFloorAt(p, out int under);
            if (floor == -2 || floor == 2)
            {
                dir = Toward(p, new Vector3(floor == 2 ? p.x : ScaleLine(bot.ScaleCol), p.y, p.z + 2f));   // on, onto a floor
                return true;
            }
            if (floor >= 0 && under != bot.ScaleCol)
            {
                // Pushed onto the other column's pan: on from that column (its places there taken afresh).
                Free(scalePlaces, bot);
                bot.ScaleCol = under;
                bot.ScaleFloor = -2;
            }
            int col = bot.ScaleCol;
            if (floor != bot.ScaleFloor)
            {
                if (floor == bot.ScaleFloor + 1) bot.ScaleLandings++;   // R928: a hop that came down on the next pan
                // Down on a new floor: its places on the floors before it are the next bots'.
                for (int f = -1; f < floor; f++) FreeRange(scalePlaces, ScaleTable(col, f), ScaleSlots, bot);
                bot.ScaleFloor = floor;
                bot.Going = false;
                StallEnd(bot);
            }
            int first = ScaleTable(col, floor), place = Claim(scalePlaces, first, ScaleSlots, bot, true);
            if (place < 0)
            {
                // Only behind the lip (a pan's place is claimed before the hop onto it): queued on the terrace.
                StallEnd(bot);
                Wait(bot, "scales");
                dir = floor < 0 ? Hold(p, ScaleQueueSpot(col, bot)) : HoldTight(p, new Vector3(ScaleLine(col), p.y, p.z));
                return true;
            }
            int q = place - first;
            var spot = ScaleSpot(col, floor, q);
            if (bot.Going && p.z < spot.z - .6f) bot.Going = false;   // pushed back: decide again
            if (!bot.Going)
            {
                if (q > 0 || Flat(spot - p).magnitude > QueueNear)
                {
                    // Behind the first place, or on its way to its place: up the line to it.
                    StallEnd(bot);
                    if (ToPlace(bot, p, spot, "scales", out dir)) return true;
                    Wait(bot, "scales");
                    dir = HoldTight(p, spot);
                    return true;
                }
                // The first place: the hop onto the next floor - the Run as it comes, the others when it carries - and a place
                // there (the mint landing needs none), claimed only then.
                int next = floor + 1;
                if ((rule != Policy.Run && !ScaleHopFrom(bot, p, col, floor, clock, rule, now))
                    || (next <= 1 && Claim(scalePlaces, ScaleTable(col, next), ScaleSlots, bot, false) < 0))
                {
                    Stall(bot, now);
                    Wait(bot, "scales");
                    dir = HoldTight(p, spot);
                    return true;
                }
                StallEnd(bot);
                bot.Going = true;
            }
            // On to the edge along the line and over: a jump within TakeoffEdge of it, or once the ray ahead finds no floor.
            float edge = FarEdge(col, floor, p.x);
            dir = Toward(p, new Vector3(ScaleLine(col), p.y, edge + 1.5f));
            if (now - bot.SettledOn < .15f || now - bot.LastJump < .6f) return true;
            if (edge - p.z <= TakeoffEdge || !TopAhead(p, dir, ScaleTop(LiveScales(clock), col, floor)))
            {
                jump = true;
                bot.InAir = true;
                bot.TakeoffTime = now;
                bot.ScaleHops++;
                // R928: the dive, DiveDelay after the take-off - the careful bots' chosen with the hop (ScaleHopAhead), the Run's
                // DiveAfter; none in the scalesjump probe.
                bot.DiveAt = probe == Probe.ScalesJump ? -1f : now + (float)(bot.DiveDelay >= 0 ? bot.DiveDelay : R.DiveAfter);
                bot.DiveDelay = -1;
            }
            return true;
        }

        // The Run's column: the nearer. The others': the one fewer bots are making for (on their scales step with a column), the
        // nearer on a tie.
        static int ChooseColumn(Bot bot, Vector3 p, Policy rule)
        {
            int near = p.x < 0f ? R.ScaleWest : R.ScaleEast;
            if (rule == Policy.Run) return near;
            int west = 0, east = 0;
            foreach (var other in bots)
            {
                if (other == bot || Vacant(other) || other.ScaleCol == 0 || StepOf(other) != Step.Scales) continue;
                if (other.ScaleCol < 0) west++;
                else east++;
            }
            return west == east ? near : west < east ? R.ScaleWest : R.ScaleEast;
        }

        // Whether a careful bot at p on its column's floor hops on now: ScaleHopAhead from its first place - its take-off at its
        // pace from where it stands, Startup more from standing - with RiseMargin; after ScaleStallBreak s stalled there at no
        // margin. R928: both careful bots sprint at the scales (a pan stands up to 0.44 m higher than the one a lone rider sinks,
        // and the 3.3 m gaps want the sprint's jump and dive there), at the run's pace when the stamina is out; a Run that gave up
        // there (Rule: the Jumper's timing) sprints there too (Drive), as a player who fell twice would.
        static bool ScaleHopFrom(Bot bot, Vector3 p, int column, int floor, double clock, Policy rule, float now)
        {
            bool sprints = bot.Policy != Policy.Run || bot.GaveUp.Contains(R.BeatScales);
            double v = sprints && Stamina(bot) >= SprintStamina ? R.SprintSpeed : R.RunSpeed, margin = RiseMargin(rule);
            if (bot.StallSince >= 0f && now - bot.StallSince >= ScaleStallBreak) margin = 0;
            double toTakeoff = (Standing(bot, v) ? Startup : 0) + Math.Max(0, FarEdge(column, floor, p.x) - TakeoffEdge - p.z) / v;
            bool go = ScaleHopAhead(LiveScales(clock), column, floor, toTakeoff, ScaleGap(floor, Math.Abs(p.x - ScaleLine(column))), v, margin, out double after);
            if (go) bot.DiveDelay = after;
            return go;
        }

        // The scales' state now: the scene's (VaultScales - its angles, their speeds and the riders it counted last), or level and
        // still if the scene has none.
        static ScaleState LiveScales(double clock)
        {
            var s = new ScaleState { Clock = clock };
            if (scales == null) return s;
            s.Roll = scales.Roll;
            s.RollSpeed = scales.RollSpeed;
            s.Pitch = scales.Pitch;
            s.PitchSpeed = scales.PitchSpeed;
            s.SouthWest = scales.Riders(R.ScaleWest, R.ScaleSouth);
            s.SouthEast = scales.Riders(R.ScaleEast, R.ScaleSouth);
            s.NorthWest = scales.Riders(R.ScaleWest, R.ScaleNorth);
            s.NorthEast = scales.Riders(R.ScaleEast, R.ScaleNorth);
            return s;
        }

        // A floor's top at a state (the terrace and the mint landing at Terrace; a pan where ScalePanTop puts it) and how fast it
        // rises (m/s).
        static float ScaleTop(ScaleState s, int column, int floor) =>
            floor < 0 || floor > 1 ? Fl(R.Terrace) : R.ScalePanTop(column, ScaleRow(floor), s.Roll, s.Pitch);

        static float ScaleClimb(ScaleState s, int column, int floor) =>
            floor < 0 || floor > 1 ? 0f : -R.ScaleArm * (column * s.RollSpeed + ScaleRow(floor) * s.PitchSpeed);

        // The gap from floor f's far edge to the next floor, d off the line: a ledge's (the terrace's to the south pan, the north
        // pan's to the mint landing) or the column's two pans'.
        static double ScaleGap(int floor, double d) => floor == 0 ? R.ScaleRowGap(d) : R.ScaleLedgeGap(d);

        // Whether a hop off floor `floor` of `column` taken `toTakeoff` s from now, at v, carries over `gap` onto the next floor
        // with `margin` of rise to spare: the state stepped on to the take-off by the Rules (ScaleStep, the targets of the riders
        // counted), the body thrown up by the jump and the take-off floor's climb then (a sinking floor throws it lower), the hips
        // running on from TakeoffEdge short of the edge - onto the next floor as it stands when the body comes down, the state
        // stepped on through the jump's air time with the hopping bot off its pan. R928 (the user's 3.3 m "점프+슬라이딩" gaps):
        // a jump and a dive, the chest landing DiveSpare past the edge (JumpDiveReach and DiveChest); diveAfter the latest dive
        // that still does (a dive too soon slides on off the pan's far side), never sooner than DiveAfter, -1 when none does.
        static bool ScaleHopAhead(ScaleState s, int column, int floor, double toTakeoff, double gap, double v, double margin, out double diveAfter)
        {
            float dt = Mathf.Max(.005f, Time.fixedDeltaTime);
            StepScales(ref s, toTakeoff, dt);
            if (floor >= 0 && floor <= 1)
            {
                if (floor == 0 && column < 0) s.SouthWest = Math.Max(0, s.SouthWest - 1);
                if (floor == 0 && column > 0) s.SouthEast = Math.Max(0, s.SouthEast - 1);
                if (floor == 1 && column < 0) s.NorthWest = Math.Max(0, s.NorthWest - 1);
                if (floor == 1 && column > 0) s.NorthEast = Math.Max(0, s.NorthEast - 1);
            }
            double h0 = ScaleTop(s, column, floor), up = Math.Max(.5, R.JumpUpSpeed + ScaleClimb(s, column, floor));
            double boost = (up * up - R.JumpUpSpeed * R.JumpUpSpeed) / (2 * R.RiseGravity);
            double rise = ScaleTop(s, column, floor + 1) - h0 - boost;
            StepScales(ref s, R.JumpAirSeconds(rise), dt);
            rise = ScaleTop(s, column, floor + 1) - h0 - boost;
            double need = TakeoffEdge + gap + DiveSpare;
            for (double after = DiveLatest; after >= R.DiveAfter - 1e-9; after -= .02)
                if (R.JumpDiveReach(rise + margin, v, after) + R.DiveChest >= need)
                {
                    diveAfter = after;
                    return true;
                }
            diveAfter = -1;
            return false;
        }

        // The scales' state `seconds` on, stepped as the authority steps it (RoyalVaultRules.ScaleStep toward ScaleRollTarget and
        // ScalePitchTarget of the state's riders) in steps of dt.
        static void StepScales(ref ScaleState s, double seconds, float dt)
        {
            int steps = Mathf.Max(0, Mathf.RoundToInt((float)(seconds / dt)));
            for (int i = 0; i < steps; i++)
            {
                int west = s.SouthWest + s.NorthWest, east = s.SouthEast + s.NorthEast, south = s.SouthWest + s.SouthEast, north = s.NorthWest + s.NorthEast;
                R.ScaleStep(ref s.Roll, ref s.RollSpeed, R.ScaleRollTarget(east, west, s.Clock), dt);
                R.ScaleStep(ref s.Pitch, ref s.PitchSpeed, R.ScalePitchTarget(north, south, s.Clock), dt);
                s.Clock += dt;
            }
        }

        // A wait at a floor's first place on the scales (the rise too much for its rule, or no room on the next pan): the longest
        // unbroken one is the bot's stall (spec v6 7: nobody longer than 20 s).
        static void Stall(Bot bot, float now)
        {
            if (bot.StallSince < 0f) bot.StallSince = now;
            bot.ScaleStall = Mathf.Max(bot.ScaleStall, now - bot.StallSince);
        }

        static void StallEnd(Bot bot) => bot.StallSince = -1f;

        // ------------------------------------------------------------------ places (R927's Act 3 tables; R928 every crowded device)

        // The place of table[first..first + count) the bot holds, or -1.
        static int Held(Bot[] table, int first, int count, Bot bot)
        {
            for (int i = first; i < first + count; i++)
                if (table[i] == bot) return i;
            return -1;
        }

        // The place the bot holds there, else the lowest free one (now its), else -1; with moveUp, a bot holding one moves to a
        // lower one as it frees. A place whose bot is through, falling or out of the run is free (Vacant).
        static int Claim(Bot[] table, int first, int count, Bot bot, bool moveUp)
        {
            int held = Held(table, first, count, bot);
            if (held >= 0 && !moveUp) return held;
            int end = held >= 0 ? held : first + count;
            for (int i = first; i < end; i++)
            {
                if (!Vacant(table[i])) continue;
                if (held >= 0) table[held] = null;
                table[i] = bot;
                return i;
            }
            return held;
        }

        static bool Vacant(Bot b) => b == null || !b.Running || b.Done || b.FallPending;

        // R929: place `index` of the table for the bot - true if it holds it or it was free (now its).
        static bool ClaimAt(Bot[] table, int index, Bot bot)
        {
            if (table[index] == bot) return true;
            if (!Vacant(table[index])) return false;
            table[index] = bot;
            return true;
        }

        static void Free(Bot[] table, Bot bot)
        {
            for (int i = 0; i < table.Length; i++)
                if (table[i] == bot) table[i] = null;
        }

        static void FreeRange(Bot[] table, int first, int count, Bot bot)
        {
            for (int i = Math.Max(0, first); i < first + count && i < table.Length; i++)
                if (table[i] == bot) table[i] = null;
        }

        static void ReleasePlaces(Bot bot)
        {
            foreach (var table in placeTables) Free(table, bot);
        }

        static void ClearPlaces()
        {
            foreach (var table in placeTables) Array.Clear(table, 0, table.Length);
        }

        // On to a place more than 0.35 m off (true; false: there). Within QueueNear of it the bot is shuffling up in a queue -
        // a wait of the device's kind, not pressing on (the stuck watch, Unstick).
        const float QueueNear = 1.2f;

        static bool ToPlace(Bot bot, Vector3 p, Vector3 spot, string kind, out Vector3 dir)
        {
            float off = Flat(spot - p).magnitude;
            dir = off > .35f ? Toward(p, spot) : Vector3.zero;
            if (off <= .35f) return false;
            if (off < QueueNear) Wait(bot, kind);
            return true;
        }

        // As ToPlace, but a bot on a front place (the one that goes next) decides from anywhere within QueueNear of it: another
        // bot can stand on the place itself - one shoved back out, or two shuffling past each other to their places - and each
        // pressed toward the other's place for ever (the full samples of 11-29: a whole run's twelve bots at the round door for
        // three minutes, two of them pushing on each other at its first place).
        static bool ToFrontPlace(Bot bot, Vector3 p, Vector3 spot, string kind, bool front, out Vector3 dir)
        {
            if (front && Flat(spot - p).magnitude < QueueNear)
            {
                dir = Vector3.zero;
                return false;
            }
            return ToPlace(bot, p, spot, kind, out dir);
        }

        // ---- V15 the coin chute ramp's rolls (J; spec v5 4.5, R927; R928 its new place): the Run its roll lane's middle (by its
        // number), blind; the others the line RollAside beside the lane PickRollLane gives them (the schedule's query: the lane
        // whose bars they would meet the fewer of) to the ramp's top - stepped aside from its coins inside the lane (R.CoinDodge and
        // DodgeSpare off their plane) and out of the other lanes' reach - jumping each of its bars when a press clears it over the
        // slope (RollJump, BarPress: up the ramp none does). Picked and lined up RampLineUp short of the ramp's foot, before the
        // sinking rolls reach a body. Through: on its feet on the balcony.
        static readonly List<RollingSchedule.Roll> rollsAhead = new List<RollingSchedule.Roll>();

        static bool Ramp(Bot bot, Vector3 p, float now, double clock, out Vector3 dir, out bool jump)
        {
            dir = Vector3.zero;
            jump = false;
            float end = Fl(R.RampZ1) + .3f;
            if (p.z >= end && bot.Feet && OnTier(bot, R.Finale)) return false;
            var rule = Rule(bot, R.BeatRamp);
            if (bot.RollLane < 0) bot.RollLane = rule == Policy.Run ? bot.Index % rampRolls.Lanes : PickRollLane(rampRolls, bot, p, clock, rule, R.RampZ1);
            float x = RollLine(rampRolls, bot.RollLane, rule == Policy.Run), z = Mathf.Min(p.z + LaneAhead, end + 1f);
            if (Mathf.Abs(p.x - x) > .4f) z = Mathf.Min(z, p.z + .6f);
            dir = Toward(p, new Vector3(x, p.y, z));
            if (rule != Policy.Run && bot.Feet && now - bot.LastJump >= .6f && RollJump(rampRolls, bot, p, clock))
            {
                jump = true;
                bot.RampJumps++;
            }
            return true;
        }

        // A roll lane's walking line: its middle (the Run's), or RollAside off it toward the ramp's middle.
        static float RollLine(Rolls rolls, int lane, bool middle)
        {
            double x = rolls.LaneX(lane), mid = (rolls.LaneX(0) + rolls.LaneX(rolls.Lanes - 1)) / 2;
            return Fl(middle ? x : x + (x > mid ? -RollAside : RollAside));
        }

        // The lane whose bars a careful bot would meet the fewer of, walking its line at its pace from here to zEnd; on a tie the
        // nearer line.
        static int PickRollLane(Rolls rolls, Bot bot, Vector3 p, double clock, Policy rule, double zEnd)
        {
            double v = Pace(bot, rule);
            int best = 0, fewest = int.MaxValue;
            float nearest = float.MaxValue;
            for (int lane = 0; lane < rolls.Lanes; lane++)
            {
                int bars = BarsMet(rolls, lane, p.z, clock, v, zEnd);
                float off = Mathf.Abs(p.x - RollLine(rolls, lane, false));
                if (bars < fewest || (bars == fewest && off < nearest))
                {
                    best = lane;
                    fewest = bars;
                    nearest = off;
                }
            }
            return best;
        }

        // How many of lane's bars come within reach of a body walking on from z0 at t0 at v until it reaches zEnd.
        static int BarsMet(Rolls rolls, int lane, double z0, double t0, double v, double zEnd)
        {
            double until = t0 + Math.Max(0, zEnd - z0) / Math.Max(v, .1);
            rolls.Leaving(lane, t0 - rolls.Duration, until, rollsAhead);
            int n = 0;
            foreach (var e in rollsAhead)
                if (!e.Statue && RollOverlap(rolls, e, z0, t0, v, out double a, out _) && a < until) n++;
            return n;
        }

        // When roll e is within reach of a body that is at zb at tb and walks on at v along +z: from a to b (false: never). The
        // roll runs down from its hole from its Time and is out of reach Duration later; it reaches the body while its axle is
        // within its round, RollReach and BodyHalf of the hips.
        static bool RollOverlap(Rolls rolls, RollingSchedule.Roll e, double zb, double tb, double v, out double a, out double b)
        {
            double u = Math.Max(0, v), w = u + R.RollSpeed, half = R.BodyHalf + RollRadius(e) + RollReach;
            double tm = (rolls.HoleZ - zb + u * tb + R.RollSpeed * e.Time) / w;
            a = Math.Max(e.Time, tm - half / w);
            b = Math.Min(e.Time + rolls.Duration, tm + half / w);
            return a < b;
        }

        static double RollRadius(RollingSchedule.Roll e) => (e.Statue ? R.RollBigDiameter : R.RollSmallDiameter) / 2;

        // Whether a careful bot presses jump now for a bar of its lane: a press from lo to hi keeps the feet over the bar's reach
        // (BarPress) from the bar reaching the body to its passing it, at the hips' own speed along +z - pressed once the
        // window's middle has come and its end has not gone.
        static bool RollJump(Rolls rolls, Bot bot, Vector3 p, double clock)
        {
            if (bot.Hips == null) return false;
            double v = Math.Max(0, LocalDir(bot.Hips.linearVelocity).z);
            rolls.Leaving(bot.RollLane, clock - rolls.Duration, clock + 1.5, rollsAhead);
            foreach (var e in rollsAhead)
            {
                if (e.Statue || !BarPress(rolls, e, p.z, clock, v, out double lo, out double hi)) continue;
                if (clock >= (lo + hi) / 2 && clock <= hi) return true;
            }
            return false;
        }

        // The presses lo..hi (0.01 s apart) after which a jump's feet stay over bar e's reach - its round and RollReach over the
        // floor under it - from the bar reaching a body at zb at tb walking on at v to its passing it (RollOverlap), the feet
        // counted from the floor where it took off. R927: on the ramp that floor rises under a body walking up (the rolls' own
        // profile, Rolls.Floor), so the window is short and at a sprint there is none. False: no press clears the bar (or it
        // never reaches the body).
        static bool BarPress(Rolls rolls, RollingSchedule.Roll e, double zb, double tb, double v, out double lo, out double hi)
        {
            lo = hi = 0;
            if (!RollOverlap(rolls, e, zb, tb, v, out double a, out double b)) return false;
            double h = R.RollSmallDiameter + RollReach;
            bool any = false;
            for (double tau = a - R.JumpAirSeconds(0); tau <= a; tau += .01)
            {
                double ground = rolls.Floor(zb + v * (tau - tb));
                bool clear = true;
                for (double s = a; clear && s < b; s += .01)
                    clear = R.JumpFeet(s - tau, R.JumpUpSpeed) >= h + rolls.Floor(rolls.HoleZ - (s - e.Time) * R.RollSpeed) - ground;
                if (clear) clear = R.JumpFeet(b - tau, R.JumpUpSpeed) >= h + rolls.Floor(rolls.HoleZ - (b - e.Time) * R.RollSpeed) - ground;
                if (!clear) continue;
                if (!any) lo = tau;
                hi = tau;
                any = true;
            }
            return any;
        }

        // When a jump's feet are over h metres, after the press: from `up` to `down` (the Pawn Rush jump: JumpUpSpeed up, gravity
        // RiseGravity rising, FallGravity falling).
        static void FeetOver(double h, out double up, out double down)
        {
            double g = R.RiseGravity, j = R.JumpUpSpeed;
            up = (j - Math.Sqrt(Math.Max(0, j * j - 2 * g * h))) / g;
            down = j / g + Math.Sqrt(2 * Math.Max(0, R.JumpApex - h) / R.FallGravity);
        }

        // ---- V10' the round vault door (K; spec v5 4.8, R927; R928 its new place, its sill flat for 2.08 m). A place in front of
        // it (DoorFan: the first on its middle line, the rest fanned out behind; a bot moves up as one frees), and from the first
        // one through the doorway on its middle line once the bot ahead is DoorFollow on - the Run whenever the door is passable,
        // the others when RoundDoorGoes - then on through, never back while in the doorway; shoved back out or shut out, it
        // decides again. Through: on its feet past the wall, its body clear of it.
        static readonly Vector2[] DoorFan =
        {
            new Vector2(0f, 0f), new Vector2(-.8f, -.5f), new Vector2(.8f, -.5f), new Vector2(0f, -1.1f), new Vector2(-1.6f, -1f), new Vector2(1.6f, -1f),
            new Vector2(-.8f, -1.6f), new Vector2(.8f, -1.6f), new Vector2(0f, -2.2f), new Vector2(-1.6f, -2.1f), new Vector2(1.6f, -2.1f), new Vector2(-2.4f, -1.6f),
        };

        static Vector3 DoorPlace(int place) =>
            new Vector3(Fl(R.ExitX) + DoorFan[place].x, Fl(R.Finale), Fl(R.DoorWallZ0) - DoorPlaceBack + DoorFan[place].y);

        // The body's way into the doorway (its front at the wall's south face) and out of it (its back past the north face).
        static float RoundDoorIn => Fl(R.DoorWallZ0 - R.BodyHalf);
        static float RoundDoorOut => Fl(R.DoorWallZ1 + R.BodyHalf);

        static bool VaultDoor(Bot bot, Vector3 p, double clock, out Vector3 dir)
        {
            dir = Vector3.zero;
            if (p.z > RoundDoorOut && bot.Feet) return false;
            var rule = Rule(bot, R.BeatBalcony);
            var through = new Vector3(Fl(R.ExitX), p.y, RoundDoorOut + 1f);
            if (p.z >= RoundDoorIn && (bot.Going || R.DoorPassableFor(clock) > 0))
            {
                dir = Toward(p, through);   // in the doorway: on through it (pushed in while it is shut: back to a place)
                return true;
            }
            if (bot.Going && bot.Feet && (p.z < RoundDoorIn - 1.2f || R.DoorPassableFor(clock) <= 0)) bot.Going = false;   // shoved or shut out
            if (bot.Going)
            {
                dir = Toward(p, through);
                return true;
            }
            int place = Claim(doorPlaces, 0, DoorPlaces, bot, true);
            var spot = place >= 0 ? DoorPlace(place) : DoorPlace(DoorPlaces - 1) + new Vector3(0f, 0f, -1f);
            if (ToFrontPlace(bot, p, spot, "round door", place == 0, out dir)) return true;
            double v = Pace(bot, rule);
            bool go = place == 0 && !DoorAhead(bot, p)
                      && (rule == Policy.Run ? R.DoorPassableFor(clock) > 0 : RoundDoorGoes(p.z, clock, v, DoorMargin(rule), Standing(bot, v) ? Startup : 0));
            if (!go)
            {
                Wait(bot, "round door");
                dir = Hold(p, spot);
                return true;
            }
            Free(doorPlaces, bot);
            bot.Going = true;
            dir = Toward(p, through);
            return true;
        }

        // Whether a body at z that sets off `start` s from t at v walks through the doorway while the door stays passable from m
        // before its way in to m after its way out, and steps in before the closing warning.
        static bool RoundDoorGoes(double z, double t, double v, double m, double start)
        {
            double into = start + Math.Max(0, RoundDoorIn - z) / v, out_ = start + Math.Max(0, RoundDoorOut - z) / v, at = t + into;
            return R.DoorPassableFor(at - m) >= out_ - into + 2 * m && R.DoorPassableFor(at) > R.DoorClosingWarnSeconds;
        }

        // Another bot going through the doorway (Going) within DoorFollow ahead. Not one merely standing in front of the first
        // place - shoved back out of the doorway, shut out, or pressed against the shut disc by the queue behind it: it waited
        // for the first place's bot to move, which waited for it (the full samples of 11-29: five, then all twelve bots at the
        // door for three minutes). The first place's bot pushes past it.
        static bool DoorAhead(Bot self, Vector3 p)
        {
            foreach (var other in bots)
            {
                if (other == self || Vacant(other) || other.Hips == null || !other.Going) continue;
                var q = Local(other.Hips.position);
                if (Mathf.Abs(q.x - Fl(R.ExitX)) < 1f && q.z > p.z && q.z < p.z + DoorFollow && Mathf.Abs(q.y - p.y) < 1.5f) return true;
            }
            return false;
        }

        // ---- V20 the chess trap board (L; spec v5 4.9, R927; R928 its new place). Out of the doorway onto rank 1 at its file
        // (StartFile), then the Run walks up its file blind; the others go square to square - the one ahead while it stays shut
        // from their way there until BoardDwell s after, else one beside them from which the one ahead does, else they hold their
        // own while it is not warned and stays shut BoardLeave s more, else they step onto the neighbour that stays shut the
        // longest past their way there (a sidestep). A square they make for is kept until reached (within half a metre of its
        // middle) while it stays shut their way there and half BoardDwell more. Rank 8 is fixed floor: straight on. Through: on
        // its feet off the board's far end.
        static Vector3 SquareMiddle(int file, int rank) => new Vector3(Fl(R.BoardSquareX(file)), Fl(R.Finale), Fl(R.BoardSquareZ(rank)));

        static bool Board(Bot bot, Vector3 p, double clock, out Vector3 dir)
        {
            dir = Vector3.zero;
            float y = Fl(R.Finale), end = Fl(R.BoardZ1 + R.BodyHalf) + .2f;
            if (p.z >= end && bot.Feet) return false;
            var rule = Rule(bot, R.BeatBoard);
            if (bot.BoardFile <= 0) bot.BoardFile = StartFile(bot);
            float fileX = Fl(R.BoardSquareX(bot.BoardFile));
            if (p.z >= R.BoardZ1 - R.BoardSquare)
            {
                dir = Toward(p, new Vector3(p.x, y, end + 1f));   // rank 8: off the board
                return true;
            }
            // Along rank 1 to its file - until it has chosen a square: a careful bot's choice may be the next file's square on rank
            // 1 (a sidestep), and walking back to its file from there undid it for ever (the first board probe, 11-29: a Jumper
            // between files g and f for 112 s).
            if (p.z < R.BoardZ0 + R.BoardSquare - R.BodyHalf && bot.ToRank <= 0 && Mathf.Abs(p.x - fileX) > .3f)
            {
                dir = Toward(p, new Vector3(fileX, y, Mathf.Max(p.z, Fl(R.BoardSquareZ(1)))));   // along rank 1 to its file
                return true;
            }
            if (rule == Policy.Run)
            {
                dir = Toward(p, new Vector3(fileX, y, end + 1f));
                return true;
            }
            int f = Mathf.Clamp(R.BoardFileAt(p.x), 1, R.BoardFiles), r = Mathf.Clamp(R.BoardRankAt(p.z), 1, R.BoardRanks);
            double v = Pace(bot, rule), start = Standing(bot, v) ? Startup : 0, dwell = BoardDwell(rule);
            double Arrive(int file, int rank) => start + Flat(SquareMiddle(file, rank) - p).magnitude / v;
            bool Good(int file, int rank) => file >= 1 && file <= R.BoardFiles && rank >= 1 && rank <= R.BoardRanks
                                             && R.BoardShutFor(file, rank, clock) >= Arrive(file, rank) + dwell;
            bool kept = false, wasForced = bot.ToForced;
            int oldFile = bot.ToFile, oldRank = bot.ToRank;
            if (bot.ToRank > 0)
            {
                float off = Flat(SquareMiddle(bot.ToFile, bot.ToRank) - p).magnitude;
                bool here = bot.ToFile == f && bot.ToRank == r;
                double need = Arrive(bot.ToFile, bot.ToRank) + (bot.ToForced || here ? 0 : dwell / 2);
                kept = off >= .5f && R.BoardShutFor(bot.ToFile, bot.ToRank, clock) >= need;
            }
            if (!kept)
            {
                bot.ToForced = false;
                if (Good(f, r + 1)) { bot.ToFile = f; bot.ToRank = r + 1; }
                else
                {
                    int side = 0;
                    double best = -1;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        double ahead = R.BoardShutFor(f + s, r + 1, clock);
                        if (Good(f + s, r) && ahead >= Arrive(f + s, r) + R.BoardSquare / v + dwell && ahead > best)
                        {
                            best = ahead;
                            side = s;
                        }
                    }
                    if (side != 0) { bot.ToFile = f + side; bot.ToRank = r; }
                    else if (!R.BoardTileWarn(f, r, clock) && R.BoardShutFor(f, r, clock) >= BoardLeave(rule, v)) { bot.ToFile = f; bot.ToRank = r; }
                    else
                    {
                        // Warned, or about to open under it: the neighbour that stays shut the longest past its way there.
                        double most = double.MinValue;
                        int toF = f, toR = r;
                        foreach (var (nf, nr) in new[] { (f - 1, r), (f + 1, r), (f, r + 1), (f, r - 1) })
                        {
                            if (nf < 1 || nf > R.BoardFiles || nr < 1 || nr > R.BoardRanks) continue;
                            double spare = R.BoardShutFor(nf, nr, clock) - Arrive(nf, nr);
                            if (spare > most)
                            {
                                most = spare;
                                toF = nf;
                                toR = nr;
                            }
                        }
                        if (!wasForced || toF != oldFile || toR != oldRank) bot.BoardSidesteps++;   // one a new square
                        bot.ToFile = toF;
                        bot.ToRank = toR;
                        bot.ToForced = true;
                    }
                }
            }
            var to = SquareMiddle(bot.ToFile, bot.ToRank);
            if (bot.ToFile == f && bot.ToRank == r && Flat(to - p).magnitude <= .35f)
            {
                Wait(bot, "board");
                dir = Hold(p, to);
                return true;
            }
            dir = Toward(p, to);
            return true;
        }

        // The rules a bot uses at a beat: its own, or the Jumper's once it gave up being blind there (2 falls, 3 knockdowns, or at
        // the climb 3 punches).
        static Policy Rule(Bot bot, int beat) => bot.GaveUp.Contains(beat) ? Policy.Jumper : bot.Policy;

        static void GiveUp(Bot bot, int beat)
        {
            if (beat < 0 || bot.Policy == Policy.Jumper || bot.GaveUp.Contains(beat)) return;
            bot.FallsAt.TryGetValue(beat, out int falls);
            bot.DownsAt.TryGetValue(beat, out int downs);
            bool punched = beat == R.BeatClimb && bot.Punches >= 3;
            if (falls < 2 && downs < 3 && !punched) return;
            bot.GaveUp.Add(beat);
            bot.GaveUpCount++;
        }

        // A bot pushing on (not waiting) but not moving along its way for half a second jumps, at most every 1.2 s.
        static bool Unstick(Bot bot, Vector3 dir, float now)
        {
            if (bot.Waiting || dir.sqrMagnitude < .25f || bot.Hips == null || !bot.Feet) { bot.PressSince = -1f; return false; }
            if (Vector3.Dot(Flat(LocalDir(bot.Hips.linearVelocity)), dir) > .8f) { bot.PressSince = -1f; return false; }
            if (bot.PressSince < 0f) bot.PressSince = now;
            if (now - bot.PressSince < .5f || now - bot.LastJump < 1.2f) return false;
            bot.PressSince = -1f;
            return true;
        }

        static void Park(Bot bot, Vector3 p)
        {
            var spot = ParkSpot(bot);
            var move = WorldDir(Flat(spot - p).magnitude > .6f ? Toward(p, spot) : Vector3.zero);
            move.y = 0f;
            bot.Driver.SetCommand(new CharacterCommand { Move = move, Aim = move.sqrMagnitude > 1e-4f ? move.normalized : sectionRoot.forward });
        }

        // The time a fall lost: from going in to back on its feet as far on as it was (R928: one way, so the beats' own times are
        // beats.csv's).
        static void Progress(Bot bot, Vector3 p, float now)
        {
            if (!bot.Feet || now < bot.SettledAt) return;
            if (bot.FallOpen && p.z >= bot.FallProgress) MadeGood(bot, now);
            if (!bot.FallOpen) bot.ProgressZ = Mathf.Max(bot.ProgressZ, p.z);
        }

        // Back as far on as before the falls (or through the finish): their lost time is closed and they count as recovered.
        static void MadeGood(Bot bot, float now)
        {
            if (!bot.FallOpen) return;
            float lost = now - bot.FellAt;
            bot.Lost += lost;
            bot.Recovered += bot.OpenFalls;
            bot.OpenFalls = 0;
            bot.FallOpen = false;
            if (bot.FallVisit != null) bot.FallVisit.Lost += lost;
        }

        // ------------------------------------------------------------------ watching

        static void Watch(float now, float dt)
        {
            double clock = ObstacleClock.Now;
            float cell0 = ZoneEnd(0), cell1 = ZoneStart(1);
            foreach (var bot in bots)
            {
                if (!bot.Running || bot.Done || bot.Hips == null) continue;
                var world = bot.Hips.position;
                var p = Local(world);
                var v = LocalDir(bot.Hips.linearVelocity);
                if (bot.Waiting) AddWait(bot, dt);
                if (Alone(bot, p)) bot.Alone += dt;
                // Stopped in the hammers' rest cell (R928: every careful crossing stops there once - both zones in one clear
                // window take 4.0 m/s).
                if (p.z > cell0 && p.z < cell1 && Mathf.Abs(p.y - Fl(R.Gallery)) < 1f && (bot.Waiting || Flat(v).magnitude < .3f)) bot.CellStop = true;
                if (bot.HammerPassOf >= 0)
                {
                    double axle = R.HammerAxleZ[bot.HammerPassOf];
                    if (p.z < axle - R.HammerZoneHalf || p.z > axle + R.HammerZoneHalf) bot.HammerPassOf = -1;
                }
                // R928: in a blowing jet's box (a fall off the roof soon after is the wind's, OnFall).
                if (InBlowingBox(p, clock)) bot.BlownAt = now;
                // Between a fall and the respawn's settling nothing is judged.
                if (bot.FallPending || now < bot.SettledAt)
                {
                    bot.CheckAt = p;
                    bot.CheckTime = now;
                    bot.InsideSince = bot.DiscInsideSince = -1f;
                    continue;
                }
                FlungWatch(bot, p, v, now);
                PinWatch(bot, world, now);
                if (Carried(bot, now)) CarryWatch(bot, world, v, now);
                else bot.CarryInsideSince = -1f;
                // Stuck: under 0.4 m in 4 s pressing on (a wait is not stuck) - the height a climber gains counts as getting on.
                if (bot.Waiting)
                {
                    bot.CheckAt = p;
                    bot.CheckTime = now;
                }
                if (now - bot.CheckTime >= 4f)
                {
                    float got = Flat(p - bot.CheckAt).magnitude + Mathf.Max(0f, p.y - bot.CheckAt.y);
                    if (got < .4f && now - bot.LastHit > 2.5f)
                    {
                        bot.Stuck++;
                        Anomaly(bot, "stuck 4 s pressing on" + (PawnClimbing(bot) ? " (on the wall)" : "") + ", near " + Near(world));
                    }
                    bot.CheckAt = p;
                    bot.CheckTime = now;
                }
            }
        }

        // A wait's seconds, by its kind (Bot.WaitBy) and in its beat.
        static void AddWait(Bot bot, float dt)
        {
            if (string.IsNullOrEmpty(bot.WaitKind)) return;
            bot.WaitBy[bot.WaitKind] = (bot.WaitBy.TryGetValue(bot.WaitKind, out float s) ? s : 0f) + dt;
            if (bot.Visit != null) bot.Visit.Waits += dt;
        }

        // No other bot on the course within 3 m.
        static bool Alone(Bot self, Vector3 p)
        {
            foreach (var other in bots)
            {
                if (other == self || !other.Running || other.Done || other.FallPending || other.Hips == null) continue;
                if (Flat(Local(other.Hips.position) - p).magnitude < 3f) return false;
            }
            return true;
        }

        // R928: hips in a blowing jet's box - the Rules' cell by the walk's width, WindBoxTall over the roof - or a body's half off
        // it (any part of a body in the box is carried, VaultWindJet).
        static bool InBlowingBox(Vector3 p, double clock)
        {
            if (p.y < R.Roof - .5 || p.y > R.Roof + R.WindBoxTall + R.BodyHalf || Math.Abs(p.x - R.RoofWalkX) > R.RoofWalkHalf + R.BodyHalf) return false;
            for (int i = 0; i < R.WindPhase.Length; i++)
                if (R.WindBlowing(i, clock) && p.z > R.WindZ0(i) - R.BodyHalf && p.z < R.WindZ1(i) + R.BodyHalf) return true;
            return false;
        }

        // Flung (R725): judged only at or above the beat's lowest floor less 1 m; over 10 m/s across, over 8 m/s up, or the hips
        // more than 3 m above the beat's highest floor.
        static void FlungWatch(Bot bot, Vector3 p, Vector3 v, float now)
        {
            int beat = bot.Visit != null ? bot.Visit.Beat : -1;
            Floors(beat, out float lowest, out float highest);
            bool judged = p.y >= lowest - 1f;
            float across = Flat(v).magnitude, rise = p.y - highest;
            bool flung = judged && (across > 10f || v.y > 8f || rise > 3f);
            if (judged)
            {
                bot.MaxSpeed = Mathf.Max(bot.MaxSpeed, across);
                bot.MaxRise = Mathf.Max(bot.MaxRise, rise);
            }
            if (flung && !bot.InFlung)
            {
                bot.InFlung = true;
                bot.FlungAt = now;
                bot.Flung++;
                Anomaly(bot, "flung: " + S(across) + " m/s across, " + S(v.y) + " m/s up, hips " + S(rise, "0.00") + " m over the beat's highest floor");
            }
            else if (!flung && bot.InFlung && now - bot.FlungAt > 1f) bot.InFlung = false;
        }

        // Knocked down by a roof drawer and not on its feet since, for at most DrawerCarry s.
        static bool Carried(Bot bot, float now) => bot.DrawerDownAt >= 0f && now - bot.DrawerDownAt < DrawerCarry;

        // Lowest and highest floor of each beat, the Rules' tiers (R928): the lowest is where the beat begins - the coins from the
        // forecourt's Ground to J1's Gallery, the climb up to the apron's Roof, the terrace under the walk's Roof (the drop lands on
        // it), the scales' pans about the Terrace by ScaleRiseMax, the ramp from the Terrace to the Finale.
        static void Floors(int beat, out float lowest, out float highest)
        {
            switch (beat)
            {
                case R.BeatForecourt: lowest = highest = Fl(R.Ground); return;
                case R.BeatCoins: lowest = Fl(R.Ground); highest = Fl(R.Gallery); return;
                case R.BeatJ1:
                case R.BeatBridge: lowest = highest = Fl(R.Gallery); return;
                case R.BeatClimb: lowest = Fl(R.Gallery); highest = Fl(R.Roof); return;
                case R.BeatRoof: lowest = highest = Fl(R.Roof); return;
                case R.BeatTerrace: lowest = Fl(R.Terrace); highest = Fl(R.Roof); return;
                case R.BeatScales: lowest = Fl(R.Terrace - R.ScaleRiseMax); highest = Fl(R.Terrace + R.ScaleRiseMax); return;
                case R.BeatMintLanding: lowest = highest = Fl(R.Terrace); return;
                case R.BeatRamp: lowest = Fl(R.Terrace); highest = Fl(R.Finale); return;
                case R.BeatBalcony:
                case R.BeatBoard:
                case R.BeatRunout: lowest = highest = Fl(R.Finale); return;
                default: lowest = -1e4f; highest = 1e4f; return;   // outside every beat: only the speeds are judged
            }
        }

        // Pinned: as the yard (inside something solid 1.5 s - not the round door's disc, which has its own watch, so one event
        // counts once); in the round door's disc 0.3 s while it collides with the bot (its closing shove lets bots through, spec
        // v5 4.8).
        static void PinWatch(Bot bot, Vector3 world, float now)
        {
            var inside = SolidAt(world);
            if (inside == null) { bot.InsideSince = -1f; bot.SolidPinned = false; }
            else if (bot.InsideSince < 0f) bot.InsideSince = now;
            else if (!bot.SolidPinned && now - bot.InsideSince > 1.5f)
            {
                bot.SolidPinned = true;
                bot.Pinned++;
                Anomaly(bot, "pinned: inside " + inside.name + " for 1.5 s");
            }
            if (roundDisc != null && Inside(roundDisc, world) && Collides(bot, roundDisc))
            {
                if (bot.DiscInsideSince < 0f) bot.DiscInsideSince = now;
                if (!bot.DiscPinned && now - bot.DiscInsideSince >= .3f)
                {
                    bot.DiscPinned = true;
                    bot.RoundDoorPins++;
                    bot.Pinned++;
                    Anomaly(bot, "round door pin: hips inside the disc 0.3 s, not let through");
                }
            }
            else { bot.DiscInsideSince = -1f; bot.DiscPinned = false; }
        }

        // Any part of the bot still collides with that collider (YardImpact's let-through ignores the pair).
        static bool Collides(Bot bot, Collider c)
        {
            if (!c.enabled || !c.gameObject.activeInHierarchy) return false;
            foreach (var part in bot.Parts)
                if (part != null && part.enabled && part.gameObject.activeInHierarchy && !Physics.GetIgnoreCollision(c, part)) return true;
            return false;
        }

        static bool Inside(Collider c, Vector3 p)
        {
            if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) return false;
            if (c is MeshCollider mesh && !mesh.convex) return c.bounds.Contains(p);
            return (c.ClosestPoint(p) - p).sqrMagnitude < 1e-6f;
        }

        // The solid thing the hips are in (within 0.12 m of their middle; not a pawn or the round door's disc), or null.
        static Collider SolidAt(Vector3 world)
        {
            int n = Physics.OverlapSphereNonAlloc(world, .12f, overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = overlaps[i];
                if (c == roundDisc || c.GetComponentInParent<ICharacterDriver>() != null) continue;
                return c;
            }
            return null;
        }

        // A body a roof drawer's knockdown carries (Carried), judged by the watches as any other: what the carry did to it is also
        // kept for the report - its fastest speeds, and its longest stay inside something solid.
        static void CarryWatch(Bot bot, Vector3 world, Vector3 v, float now)
        {
            carryAcross = Mathf.Max(carryAcross, Flat(v).magnitude);
            carryUp = Mathf.Max(carryUp, v.y);
            var inside = SolidAt(world);
            if (inside == null) { bot.CarryInsideSince = -1f; return; }
            if (bot.CarryInsideSince < 0f) bot.CarryInsideSince = now;
            if (now - bot.CarryInsideSince > carryInside)
            {
                carryInside = now - bot.CarryInsideSince;
                carryInsideOf = inside.name;
            }
        }

        // The beat the hips are in (the Rules' table, R.BeatAt: what RoyalVaultBuilder.Beats gives the section); a change closes
        // one beats.csv visit and opens the next.
        static void UpdateBeat(Bot bot, Vector3 p, float now)
        {
            int beat = BeatOf(p);
            if (bot.Visit != null && bot.Visit.Beat == beat) return;
            float t = now - bot.Started;
            if (bot.Visit != null) bot.Visit.Out = t;
            bot.Visit = new BeatVisit { Beat = beat, In = t };
            bot.Visits.Add(bot.Visit);
            if (run == 0 && !NoCapture && beat >= 0 && pictured.Add(beat)) SchedulePicture(beat);
        }

        static int BeatOf(Vector3 local) => R.BeatAt(local.x, local.y, local.z);

        static string BeatName(int beat) => beat >= 0 && beat < R.BeatName.Length ? R.BeatName[beat] : "(none)";

        static void CloseVisit(Bot bot, float now)
        {
            if (bot.Visit != null && float.IsNaN(bot.Visit.Out)) bot.Visit.Out = now - bot.Started;
        }

        // ------------------------------------------------------------------ events

        static Bot Find(ICharacterDriver driver) => driver == null ? null : bots.FirstOrDefault(b => b.Driver == driver);

        static void OnHit(ICharacterDriver driver, Component source, Vector3 push, float knockdown)
        {
            var bot = Find(driver);
            if (bot == null || !bot.Running || bot.Done || sectionRoot == null) return;
            string kind = Kind(source);
            // R929: a climb drawer's punch tells its row (VaultDrawerPunch.Row, 0 at the foot).
            if (source is VaultDrawerPunch punch) bot.PunchRow = punch.Row;
            Hit(bot, kind, LocalDir(push), knockdown, Device(kind) == "hammer" ? Nearest(R.HammerAxleZ, ObstacleZ(source)) : -1);
        }

        // A roll's hit (RollingSpawner.Hit: who, and the setup's word for a big or a small roll; R927): a big one - a coin - knocks
        // down (RollBigKnockdown), a bar staggers, pushed back down the ramp and up as the Rules give it (R928: the ramp's rolls are
        // the vault's only ones).
        static readonly string BigRollWord = new RollingSpawner.Setup().BigHit;

        static void OnRollHit(GameObject who, string what)
        {
            if (who == null || sectionRoot == null) return;
            var bot = bots.FirstOrDefault(b => b.Driver is Component c && c != null && c.gameObject == who);
            if (bot == null || !bot.Running || bot.Done) return;
            bool big = what == BigRollWord;
            double back = big ? R.RampRollBigPush : R.RollSmallPush, lift = big ? R.RampRollBigLift : R.RollSmallLift;
            Hit(bot, "ramp" + (big ? " coin" : " bar"), new Vector3(0f, Fl(lift), -Fl(back)), big ? Fl(R.RollBigKnockdown) : 0f, -1);
        }

        // Every hit's book-keeping (push in the section frame): the device it met, its beat's hits, a knockdown or a stagger by
        // device, the give-up rule, and a hits.csv row once the push has played out (FlushHits). A board tile's let-through
        // (its shell's zero push on a body falling through a closing tile) is part of a fall, not a hit: counted on its own.
        static void Hit(Bot bot, string kind, Vector3 push, float knockdown, int hammer)
        {
            float now = Time.time;
            string device = Device(kind);
            var p = bot.Hips != null ? Local(bot.Hips.position) : Vector3.zero;
            int beat = bot.Visit != null ? bot.Visit.Beat : BeatOf(p);
            var met = DeviceStep(device);
            if (met != Step.Pass) bot.Met.Add(met);
            if (device == "tile")
            {
                bot.TileLetThroughs++;
                return;
            }
            bot.LastHit = now;
            if (bot.Visit != null) bot.Visit.Hits++;
            if (hammer >= 0)
            {
                // A pass: one stay in that hammer's zone; a second hit in it is a double hit.
                if (bot.HammerPassOf != hammer)
                {
                    bot.HammerPassOf = hammer;
                    bot.HammerPassHits = 0;
                }
                if (++bot.HammerPassHits == 2) bot.HammerDouble++;
            }
            if (device == "punch")
            {
                // A climb drawer's punch (no knockdown): the climber lets go; three make a blind runner careful at the face.
                bot.Punches++;
                bot.PunchedAt = now;
                GiveUp(bot, R.BeatClimb);
            }
            if (knockdown > 0f)
            {
                bot.Downs++;
                Count(bot.DownsBy, device);
                bot.DownLog.Add(new KeyValuePair<string, float>(kind, now));
                // A roof drawer's knockdown carries the body off the walk (Carried) until it is up again; any other ends that.
                bot.DrawerDownAt = device == "drawer" ? now : -99f;
                if (bot.Visit != null) bot.Visit.Downs++;
                int at = DeviceBeat(device);
                if (at < 0) at = beat;
                Count(bot.DownsAt, at);
                GiveUp(bot, at);
                if (hammer == 0) bot.DownByHammer0 = true;
                if (hammer == 1) bot.DownByHammer1 = true;
            }
            else
            {
                bot.Staggers++;
                Count(bot.StaggersBy, device);
            }
            string row = string.Join(",", ProbeName, run + 1, bot.Index + 1, bot.Policy, F(now - bot.Started), kind, F(knockdown), F(push.magnitude),
                                     F(p.x), F(p.y), F(p.z), bot.Piece, BeatName(beat));
            pendingHits.Add(new PendingHit { Bot = bot, At = now, Z = p.z, MinZ = p.z, Row = row, HammerDown = hammer >= 0 && knockdown > 0f });
        }

        // Which device a hit came from, by the component that judged it (a climb drawer's punch) or the "RV ..." mover it hangs
        // under (its YardImpact shell, "<root> (hit)"); which of a set by its mover's z (R928: a gem by its cut's name, a board
        // tile by its square; R929 a climb drawer by its cell, "punch f-r" as RoyalVaultBuilder.Names.Cell). The ramp's rolls'
        // come through OnRollHit; the wind jets carry, they do not hit.
        static string Kind(Component source)
        {
            if (source == null) return "?";
            if (source is VaultDrawerPunch punch) return "punch " + RoyalVaultBuilder.Names.Cell(punch.File, punch.Row);
            for (var t = source.transform; t != null && t != sectionRoot; t = t.parent)
            {
                string n = t.name;
                for (int i = 0; i < R.GemCount; i++)
                    if (n.StartsWith(RoyalVaultBuilder.Names.Gem(i))) return "gem " + R.GemName[i];
                if (n.StartsWith("RV hammer")) return "hammer " + (Nearest(R.HammerAxleZ, ObstacleZ(source)) + 1);
                if (n.StartsWith("RV roof drawer")) return "drawer " + (Nearest(R.DrawerZ, ObstacleZ(source)) + 1);
                if (n.StartsWith(RoyalVaultBuilder.Names.VaultDoor)) return "round door";
                if (n.StartsWith("RV board tile"))
                {
                    string tile = MoverOf(source).name;
                    return "tile " + (tile.StartsWith("RV board tile ") ? tile.Substring("RV board tile ".Length) : "?");
                }
            }
            return source.name;
        }

        // The devices hits are counted by (a kind is its device, or the device and its part: "gem ruby", "hammer 2", "ramp coin";
        // R958 "guard 1".."guard 6", OnGuardStruck's).
        static readonly string[] Devices = { "gem", "hammer", "punch", "drawer", "ramp", "round door", "tile", "guard" };

        static string Device(string kind)
        {
            foreach (var d in Devices)
                if (kind == d || kind.StartsWith(d + " ")) return d;
            return "other";
        }

        // The beat whose rules a device's knockdowns count against (-1: where the bot is).
        static int DeviceBeat(string device)
        {
            switch (device)
            {
                case "gem": return R.BeatCoins;
                case "hammer": return R.BeatBridge;
                case "punch": return R.BeatClimb;
                case "drawer": return R.BeatRoof;
                case "ramp": return R.BeatRamp;
                case "round door": return R.BeatBalcony;
                case "tile": return R.BeatBoard;
                case "guard": return R.BeatCoins;
                default: return -1;
            }
        }

        // The step whose device a hit's device is (Met; Pass: none).
        static Step DeviceStep(string device)
        {
            switch (device)
            {
                case "gem": return Step.Towers;
                case "hammer": return Step.Hammer;
                case "punch": return Step.Climb;
                case "drawer": return Step.Cell;
                case "ramp": return Step.Ramp;
                case "round door": return Step.VaultDoor;
                case "tile": return Step.Board;
                case "guard": return Step.Towers;
                default: return Step.Pass;
            }
        }

        static Transform MoverOf(Component source)
        {
            var mover = source.GetComponentInParent<Obstacle>();
            return mover != null ? mover.transform : source.transform;
        }

        static float ObstacleZ(Component source) => Local(MoverOf(source).position).z;

        static int Nearest(double[] zs, float z)
        {
            int best = 0;
            for (int i = 1; i < zs.Length; i++)
                if (Math.Abs(zs[i] - z) < Math.Abs(zs[best] - z)) best = i;
            return best;
        }

        static void Count<T>(Dictionary<T, int> counts, T key)
        {
            if (key == null) return;
            counts[key] = counts.TryGetValue(key, out int n) ? n + 1 : 1;
        }

        // A fall: counted at its beat, then back on the highest checkpoint reached after the kill volume's delay - never inside
        // this callback (absolute rule 14): Respawns queues the teleport for the next editor update.
        static void OnFall(ICharacterDriver driver, KillVolume volume)
        {
            var bot = Find(driver);
            if (bot == null || !bot.Running || bot.Done || bot.FallPending || sectionRoot == null) return;
            float now = Time.time;
            var p = bot.Hips != null ? Local(bot.Hips.position) : Vector3.zero;
            // Where it fell (R927 R-F1): the beat of the column it stood in where its hips went down (DropBeat), else where it
            // last stood, else where it is - not the box the hips end in, nor the "(none)" they pass first.
            int beat = bot.DropBeat >= 0 ? bot.DropBeat : bot.FootVisit != null ? bot.FootVisit.Beat : bot.Visit != null ? bot.Visit.Beat : BeatOf(p);
            var visit = VisitOf(bot, beat, now);
            bot.Falls++;
            visit.Falls++;
            Count(bot.FallsAt, beat);
            GiveUp(bot, beat);
            // R958: a fall within GuardFallWindow s of a guard's hit is the hit's (one fall a hit); it ends the time down after
            // the hit, and a dodge still under way did not work.
            CloseGuardDown(bot, now);
            if (now - bot.GuardHitAt <= GuardFallWindow)
            {
                bot.GuardFalls++;
                bot.GuardHitAt = -99f;
            }
            EndDodge(bot, false, now);
            var step = StepOf(bot);
            if (step != Step.Pass) bot.Met.Add(step);
            // The coins' back rows (v5 3.1-3.2): a fall from the rest onward - a hop onto or off a piston row, the emerald's and the
            // diamond's gaps.
            if (beat == R.BeatCoins && (bot.InAir ? bot.TakeoffFrom : bot.TowerNode) >= R.TowerRest) bot.PistonFalls++;
            // R928: off the roof soon after the hips were in a blowing jet's box, and not swept by a drawer since: the wind's.
            if (beat == R.BeatRoof && now - bot.BlownAt < WindFall && bot.BlownAt > bot.DrawerDownAt) bot.WindBlowOffs++;
            if (bot.Stage == ClimbStage.Wall || bot.Stage == ClimbStage.Top)
            {
                // R927 (R-F6): the try ends here, once - not again at the run's end inside the kill volume's delay.
                EndClimb(bot, "fell", p, now);
                bot.Stage = ClimbStage.None;
                ReleaseClimb(bot);
            }
            if (bot.InAir)
            {
                if (step == Step.Towers) JumpRow(bot, "fall", p, bot.TakeoffFrom, -1, float.NaN, Flat(p - bot.TakeoffAt).magnitude, now);
                bot.InAir = false;
            }
            ReleasePlaces(bot);   // its places are the next bots' while it falls
            StallEnd(bot);
            // The lost time runs from the first of falls before the bot made the ground good again.
            if (!bot.FallOpen)
            {
                bot.FallOpen = true;
                bot.FellAt = now;
                bot.FallProgress = bot.ProgressZ;
                bot.FallVisit = visit;
            }
            bot.OpenFalls++;
            bot.FallPending = true;
            bot.RespawnQueued = false;
            bot.RespawnAt = now + volume.RespawnDelay;
            bot.FallRun = run;
        }

        // The bot's last stay in `beat`, or a new empty one there (a fall counted at a beat its hips never stood in the box of).
        static BeatVisit VisitOf(Bot bot, int beat, float now)
        {
            for (int i = bot.Visits.Count - 1; i >= 0; i--)
                if (bot.Visits[i].Beat == beat) return bot.Visits[i];
            float t = now - bot.Started;
            var visit = new BeatVisit { Beat = beat, In = t, Out = t };
            bot.Visits.Add(visit);
            return visit;
        }

        static void Respawns(float now)
        {
            foreach (var bot in bots)
            {
                if (!bot.FallPending || bot.RespawnQueued || now < bot.RespawnAt) continue;
                bot.RespawnQueued = true;
                var b = bot;
                EditorApplication.delayCall += () => Respawn(b);
            }
        }

        // Spot index % 6 of the highest checkpoint reached, and on from that checkpoint's way.
        static void Respawn(Bot bot)
        {
            if (!EditorApplication.isPlaying || stopping || bot.FallRun != run || !bot.Running || !bot.FallPending || bot.Driver == null) return;
            if (!bots.Contains(bot)) return;
            var at = bot.Highest != null ? bot.Highest.SpotWorld(bot.Index % 6) : World(SpawnSpot(bot.Index));
            bot.Driver.Teleport(at, sectionRoot.rotation);
            bot.Driver.SetCommand(default);
            float now = Time.time;
            bot.FallPending = bot.RespawnQueued = false;
            bot.FootVisit = null;   // it stands again where it respawns
            bot.DropBeat = -1;
            bot.FootY = float.NaN;
            bot.DrawerDownAt = bot.BlownAt = -99f;
            bot.Respawns++;
            bot.SettledAt = now + .6f;
            bot.CheckAt = Local(at);
            bot.CheckTime = now;
            Resume(bot, bot.HighestNumber);
        }

        // The highest checkpoint each bot reached in the vault (Checkpoint.Reached fires once per part: kept idempotently).
        static void OnCheckpoint(ICharacterDriver driver, Checkpoint checkpoint)
        {
            if (checkpoint == null || sectionRoot == null) return;
            var bot = Find(driver);
            if (bot == null || !bot.Running || bot.Done) return;
            var course = checkpoint.GetComponent<CourseCheckpoint>();
            if (course == null || !course.transform.IsChildOf(sectionRoot)) return;
            if (bot.Highest != null && course.Number <= bot.HighestNumber) return;
            bot.HighestNumber = course.Number;
            bot.Highest = course;
        }

        // ------------------------------------------------------------------ the pawn's climb, by reflection

        // RagdollPawn lives in RagdollLab, which this editor assembly does not reference (as PawnRushCourseSkills, Build): its
        // Climbing (on the wall), ToppingOut (on the scripted path onto the top, still Climbing), Lunging and ClimbLunges (the
        // jump on the wall), read through PropertyInfo, and the lunge numbers of its RagdollParams (P), read once. The fallbacks
        // are RagdollTuning's defaults (R41, 2026-09-27).
        static Type pawnType;
        static PropertyInfo climbingInfo, toppingInfo, lungingInfo, lungesInfo;
        static float lungeStamina = 1.2f, lungeHeight = 1f, lungeTime = .3f, lungeCooldown = .4f;

        static void FindClimbReader(GameObject body)
        {
            pawnType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("ChessFight.RagdollLab.RagdollPawn")).FirstOrDefault(t => t != null);
            if (pawnType == null) throw new InvalidOperationException("RagdollPawn not found: the bots could not tell a climber from a faller");
            climbingInfo = Bool(pawnType.GetProperty("Climbing"));
            toppingInfo = Bool(pawnType.GetProperty("ToppingOut"));
            lungingInfo = Bool(pawnType.GetProperty("Lunging"));
            lungesInfo = pawnType.GetProperty("ClimbLunges");
            if (lungesInfo != null && lungesInfo.PropertyType != typeof(int)) lungesInfo = null;
            if (climbingInfo == null || toppingInfo == null)
                throw new InvalidOperationException("RagdollPawn has no Climbing / ToppingOut: the climb step could not see the pawn take hold");
            var pawn = body != null ? body.GetComponentInChildren(pawnType) : null;
            object parameters = null;
            try { parameters = pawn != null ? pawnType.GetProperty("P")?.GetValue(pawn) : null; }
            catch (Exception e) { Log("  note climb reader: RagdollPawn.P unreadable (" + e.GetType().Name + "), the lunge numbers stay RagdollTuning's defaults"); }
            if (parameters != null)
            {
                lungeStamina = Field(parameters, "climbLungeStamina", lungeStamina);
                lungeHeight = Field(parameters, "climbLungeHeight", lungeHeight);
                lungeTime = Field(parameters, "climbLungeTime", lungeTime);
                lungeCooldown = Field(parameters, "climbLungeCooldown", lungeCooldown);
            }
            Log("Climb reader: RagdollPawn.Climbing, ToppingOut" + (lungingInfo != null ? ", Lunging" : "") + (lungesInfo != null ? ", ClimbLunges" : "")
                + " by reflection; the lunge " + S(lungeHeight, "0.##") + " m in " + S(lungeTime, "0.##") + " s for " + S(lungeStamina, "0.##")
                + " s of the bar, again after " + S(lungeCooldown, "0.##") + " s (" + (parameters != null ? "the pawn's RagdollParams" : "RagdollTuning's defaults") + ")");
        }

        static PropertyInfo Bool(PropertyInfo info) => info != null && info.PropertyType == typeof(bool) ? info : null;

        static float Field(object o, string name, float fallback)
        {
            var field = o.GetType().GetField(name);
            return field != null && field.FieldType == typeof(float) ? (float)field.GetValue(o) : fallback;
        }

        static bool Read(Bot bot, PropertyInfo info) => bot.Pawn != null && info != null && (bool)info.GetValue(bot.Pawn);
        static bool PawnClimbing(Bot bot) => Read(bot, climbingInfo);
        static bool PawnToppingOut(Bot bot) => Read(bot, toppingInfo);
        static bool PawnLunging(Bot bot) => Read(bot, lungingInfo);
        static int PawnLunges(Bot bot) => bot.Pawn != null && lungesInfo != null ? (int)lungesInfo.GetValue(bot.Pawn) : 0;

        // 0..1 of the stamina pool (IMiniGamePawn), 1 if unknown.
        static float Stamina(Bot bot) => bot.Mini != null ? bot.Mini.Stamina01 : 1f;

        // ------------------------------------------------------------------ startup reachability

        // Each bot threshold against its query's maximum over one period, or the share of a period from which its rule lets the
        // bot go, sampled at 0.02 s (R725): one it can never meet would leave the bots waiting for ever, so the run fails at once.
        // The climb's latch rule is each bot's own (its piece's climb): R929 a margin with which the soonest clear start on the
        // five files waits too long is cut, and a climb never clear takes hold at once - logged, not failed. R928: every timed
        // rule of spec v6's way - the coins' hops (the pistons and the gems), the bridge's gaps and its two hammers from their wait
        // places (R929: with the coins' shared slots over BridgeSample s, which repeat on no period), the roof's cells from their
        // joints' places, the scales' hops (simulated from level with the Rules' own state step), the ramp's careful lines, the
        // round door and the board.
        static void AssertReachable()
        {
            double t0 = ObstacleClock.Now;
            var failed = new List<string>();
            Log("Startup reachability: every bot threshold against its query's maximum, or the share of a period (or a sample) its rule goes in (from clock "
                + t0.ToString("0.00", CultureInfo.InvariantCulture) + "):");
            Reach("coins: gap + take-off distance (m) against a run's hop onto the next row", R.TowerGap + TakeoffEdge,
                  R.JumpAirSeconds(R.TowerStep) * R.RunSpeed, failed);
            // The pistons and the gems (spec v6 2): the share of HopSpan from which a timing bot sets off for each timed hop at its
            // pace and margins (HopHeld) - none would leave it holding for ever.
            for (int k = 1; k <= R.TowerCount; k++)
            {
                if (!Timed(k)) continue;
                bool pistons = R.TowerMoves(k) || R.TowerMoves(k + 1);
                int gem = R.GemAfterRow(k);
                string what = (pistons ? "the pistons" : "") + (pistons && gem >= 0 ? " and " : "") + (gem >= 0 ? "the " + R.GemName[gem] : "");
                for (int side = R.SideWest; side <= R.SideEast; side += 2)
                    foreach (var rule in new[] { Policy.Jumper, Policy.Sprint })
                        foreach (double v in rule == Policy.Sprint ? new[] { R.SprintSpeed, R.RunSpeed } : new[] { R.RunSpeed })
                        {
                            double share = HopShare(k, side, v, HopMargin(rule), t0);
                            string name = "coin hop " + k + "-" + (k + 1 > R.TowerCount ? "J1" : (k + 1).ToString()) + (side < 0 ? " west" : " east")
                                          + ", " + rule + " at " + D(v, "0.0") + " m/s";
                            Log("  " + (share > 0 ? "ok   " : "FAIL ") + name + ": sets off from " + D(100 * share, "0") + " % of " + D(HopSpan, "0") + " s ("
                                + what + "; CoinHopGoes, " + D(HopMargin(rule), "0.00") + " s margins)");
                            if (!(share > 0)) failed.Add(name);
                        }
            }
            GuardsNote();
            BridgeReachable(t0, failed);
            ClimbRules(t0, failed);
            RoofReachable(t0, failed);
            ScalesReachable(t0, failed);
            RampReachable(t0, failed);
            FinaleReachable(t0, failed);
            if (failed.Count > 0) throw new InvalidOperationException("startup reachability failed: " + string.Join("; ", failed));
        }

        // The share of HopSpan s (0.02 s samples) at which a timing bot taking off for the hop off row k on lane `side` at v with
        // margins m sets off (HopHeld): long enough for the pistons' 4 s and the ruby's 3.4 s to meet at every phase.
        const double HopSpan = 20;

        static double HopShare(int k, int side, double v, double m, double t0)
        {
            int all = 0, go = 0;
            for (double s = 0; s < HopSpan; s += .02)
            {
                all++;
                if (HopHeld(k, side, t0 + s, v, m) == null) go++;
            }
            return (double)go / all;
        }

        // R958: the coin field's guards in the startup log - information, never a failure (no rule of theirs keeps a bot waiting):
        // what the vault has, the round's numbers and the dodge, and whether a careful bot's step from standing at the run's pace
        // (Startup, then RunSpeed) takes its body out of a shot's reach (GuardHitReach of the line, DodgeClear more for the arms)
        // within the lock and the shot's shortest flight to a lane point of a band (a chest over its row's top, the pistons' rows
        // at rest; 0.25 m steps along the lane).
        static void GuardsNote()
        {
            if (guards == null)
            {
                Log("  note guards: the vault has no VaultGuards - the bots never mind guards, the guard columns stay 0");
                return;
            }
            double flight = double.MaxValue;
            for (int g = 0; g < R.GuardCount; g++)
            {
                double x = R.GuardSide(g) * R.TowerLaneX;
                for (double z = R.GuardBandZ0(g); z <= R.GuardBandZ1(g); z += .25)
                    for (int k = R.GuardNearRow(g); k <= R.GuardFarRow(g); k++)
                    {
                        if (Math.Abs(z - R.TowerZ(k)) > R.TowerDiameter(k) / 2) continue;
                        double y = R.TowerTop(k) + R.GuardAimLift;
                        R.GuardMuzzle(g, x, y, z, out double mx, out double my, out double mz);
                        flight = Math.Min(flight, Math.Sqrt((x - mx) * (x - mx) + (y - my) * (y - my) + (z - mz) * (z - mz)) / R.GuardShotSpeed);
                    }
            }
            double clear = Startup + (R.GuardHitReach + DodgeClear) / R.RunSpeed, have = R.GuardLockSeconds + flight;
            Log("  note guards: " + R.GuardCount + " (VaultGuards at " + guards.name + (guards.Frame != null ? "" : ", NOT configured: no frame, they never step")
                + "), " + D(R.GuardWarning, "0.00") + " s from sight to shot (the lock " + D(R.GuardLockSeconds, "0.00") + " s), reload "
                + D(R.GuardReloadSeconds, "0.00") + " s; a careful bot dodges a lock (or a shot due within " + D(DodgeLead, "0.0") + " s) within "
                + S(DodgeNear, "0.0") + " m of its chest - the hop on if it goes now, else " + S(DodgeStep, "0.0") + " m across the line; from standing at "
                + D(R.RunSpeed, "0.0") + " m/s its body is " + D(R.GuardHitReach + DodgeClear, "0.00") + " m off the line in " + D(clear, "0.00")
                + " s, against the lock and the shortest flight " + D(have, "0.00") + " s: " + (clear <= have ? "fits" : "does NOT fit (a careful bot that stood is hit)"));
        }

        // R928 (spec v6 3; R929): the bridge's gaps on every lane - the widest, a seam between round rims, with the take-off and a
        // body - against a run's level hop; the rest cell against a body; each hammer alone (on a still floor) for each careful
        // policy at the sprint and at the run: the share of a turn from which a bot standing on the coin's middle before its zone
        // sets off over the pass under the head (HammerLets, HammerMargin) - none fails. Then each of the four gaps with the
        // coins, sampled every BridgeSampleStep s over BridgeSample s from t0 at every lane's wait place, standing (Startup): the
        // share of the time a careful bot there sets off (EdgeHeld, ZoneHeld) at the sprint by its own rule and by the stall
        // break's, and at the run (its stamina out), with the worst lane's mean wait from a random moment and its longest. The
        // break's rule at the sprint never going, or an edge's own rule never, fails (the bots would stall there); a zone's own
        // rule never going in the sample is noted (every crossing there would take the break after BridgeStallBreak s).
        const double BridgeSample = 200, BridgeSampleStep = .1;

        static void BridgeReachable(double t0, List<string> failed)
        {
            double hop = R.JumpAirSeconds(0) * R.RunSpeed, widest = 0;
            for (int q = 0; q < BridgeLanes; q++) widest = Math.Max(widest, Math.Abs(LaneX(q) - R.BridgeCoinX));
            Reach("bridge: the widest gap on the widest lane, x -+" + D(widest, "0.0#") + " (a seam) + take-off + a body (m) against a run's level hop",
                  R.BridgeSeamGap(widest) + TakeoffEdge + R.BodyHalf, hop, failed);
            Reach("bridge: the rest cell between the hammers' zones (m) against a body with 0.3 m to spare either way", 2 * R.BodyHalf + .6,
                  ZoneStart(1) - ZoneEnd(0), failed);
            double turn = 360 / R.HammerDegreesPerSecond, pass = R.HammerPassLong;
            string rims = string.Join(" / ", Enumerable.Range(0, R.BridgeCoinCount).Select(c => D(R.BridgeCoinRimSpeed(c), "0.00")));
            string carry = string.Join(" / ", Enumerable.Range(0, R.BridgeCoinCount).Select(c => D(R.BridgeCoinRimSpeed(c) / (R.BridgeCoinDiameter / 2) * widest, "0.00")));
            Log("  note hammers: clear " + D(R.HammerClearWindow, "0.00") + " s of a " + D(turn, "0.00") + " s turn; the pass under a head (HammerPassLong " + D(pass, "0.00")
                + " m) takes " + D(pass / R.RunSpeed, "0.00") + " s at a run, " + D(pass / R.SprintSpeed, "0.00") + " s at a sprint; both zones in one window take "
                + D((ZoneEnd(1) - ZoneStart(0)) / R.HammerClearWindow, "0.0") + " m/s, so every careful crossing stops in the rest cell. The coins' rims at their cruise "
                + rims + " m/s; at a lane's place a coin carries a body " + carry + " m/s at most");
            for (int i = 0; i < R.HammerAxleZ.Length; i++)
                foreach (var rule in new[] { Policy.Jumper, Policy.Sprint })
                    foreach (double v in new[] { R.SprintSpeed, R.RunSpeed })
                    {
                        var spot = CoinSpot(i, 0);
                        double z0 = R.HammerAxleZ[i] - pass / 2;
                        int all = 0, go = 0;
                        for (double s = 0; s < turn; s += .02)
                        {
                            all++;
                            if (HammerLets(i, t0 + s + Startup + (z0 - spot.z) / v, pass / v, HammerMargin(rule))) go++;
                        }
                        string name = "hammer " + (i + 1) + " alone (a still floor) from coin " + (i + 1) + "'s middle, " + rule + " at " + D(v, "0.0") + " m/s";
                        Log("  " + (go > 0 ? "ok   " : "FAIL ") + name + ": sets off from " + D(100.0 * go / all, "0") + " % of the turn ("
                            + D(HammerMargin(rule), "0.00") + " s margins either side of the pass)");
                        if (go == 0) failed.Add(name);
                    }
            string[] gapName = { "J1's edge onto coin 1", "hammer 1's zone and seam 1", "hammer 2's zone and seam 2", "coin 3's edge onto the landing" };
            for (int g = 0; g < 4; g++)
            {
                bool zone = g == 1 || g == 2;
                foreach (var rule in new[] { Policy.Jumper, Policy.Sprint })
                {
                    double share = BridgeShare(g, R.SprintSpeed, HammerMargin(rule), CalmMargin(rule), true, t0, out double mean, out double longest);
                    string name = "bridge " + gapName[g] + ", " + rule + " at " + D(R.SprintSpeed, "0.0") + " m/s";
                    bool never = !(share > 0), fails = never && !zone;
                    Log("  " + (fails ? "FAIL " : never ? "note " : "ok   ") + name + ": sets off from " + D(100 * share, "0.0") + " % of " + D(BridgeSample, "0") + " s at the least of the lanes"
                        + (never ? " (none" + (zone ? ": every crossing here would take the stall break" : "") + ")" : ", mean wait " + D(mean, "0.0") + " s, longest " + D(longest, "0.0") + " s")
                        + " (" + (zone ? D(HammerMargin(rule), "0.00") + " s by the head, " : "") + D(CalmMargin(rule), "0.00") + " s by the coins, both calm)");
                    if (fails) failed.Add(name);
                }
                foreach (double v in new[] { R.SprintSpeed, R.RunSpeed })
                {
                    double share = BridgeShare(g, v, 0, 0, false, t0, out double mean, out double longest);
                    string name = "bridge " + gapName[g] + ", the stall break's rule at " + D(v, "0.0") + " m/s";
                    bool fails = !(share > 0) && v == R.SprintSpeed;
                    Log("  " + (fails ? "FAIL " : share > 0 ? "ok   " : "note ") + name + ": sets off from " + D(100 * share, "0.0") + " % of " + D(BridgeSample, "0") + " s"
                        + (share > 0 ? ", mean wait " + D(mean, "0.0") + " s, longest " + D(longest, "0.0") + " s" : " (none)") + " (no margins, only the coin it lands on calm)");
                    if (fails) failed.Add(name);
                }
                double run = BridgeShare(g, R.RunSpeed, HammerMargin(Policy.Jumper), CalmMargin(Policy.Jumper), true, t0, out double runMean, out double runLongest);
                Log("  note bridge " + gapName[g] + " at the run's pace (the stamina out), the Jumper's rule: sets off from " + D(100 * run, "0.0") + " %"
                    + (run > 0 ? ", mean wait " + D(runMean, "0.0") + " s, longest " + D(runLongest, "0.0") + " s" : " (none in the sample)"));
            }
        }

        // The least share, over the lanes' wait places (J1's front for the first gap, else the middle of the coin before it), of
        // BridgeSample s from t0 (BridgeSampleStep s apart) in which a careful bot standing there sets off over gap g at v with
        // margins mh (the hammer's) and mc (the coins'), `both` coins calm at a seam - and the worst lane's mean wait from a random
        // moment (NaN: it never goes) and its longest wait.
        static double BridgeShare(int gap, double v, double mh, double mc, bool both, double t0, out double mean, out double longest)
        {
            double least = 1;
            mean = longest = 0;
            for (int q = 0; q < BridgeLanes; q++)
            {
                var spot = gap == 0 ? FrontSpot(q) : CoinSpot(gap - 1, q);
                int all = 0, go = 0;
                double stretch = 0, squares = 0, most = 0;
                for (double s = 0; s < BridgeSample; s += BridgeSampleStep)
                {
                    all++;
                    double t = t0 + s;
                    bool ok = gap == 0 || gap == 3 ? EdgeHeld(gap, spot.x, spot.z, t, v, mc, Startup) == null
                                                   : ZoneHeld(gap - 1, spot.x, spot.z, t, v, mh, mc, both, Startup) == null;
                    if (ok)
                    {
                        go++;
                        squares += stretch * stretch;
                        stretch = 0;
                    }
                    else
                    {
                        stretch += BridgeSampleStep;
                        most = Math.Max(most, stretch);
                    }
                }
                squares += stretch * stretch;
                double share = (double)go / all, wait = go > 0 ? squares / 2 / BridgeSample : double.NaN;
                least = Math.Min(least, share);
                if (double.IsNaN(wait) || (!double.IsNaN(mean) && wait > mean)) mean = wait;
                longest = Math.Max(longest, most);
            }
            return least;
        }

        // R928 (spec v6 4): a joint against a body, and per cell the share of its device's cycle from which a careful bot standing
        // at a place of the joint before it sets off across it (CellGoes, from standing) at its pace and margins - the least of
        // the joint's places.
        static void RoofReachable(double t0, List<string> failed)
        {
            Reach("roof: a joint (m) against a body with 0.15 m to spare either way", 2 * R.BodyHalf + .3, R.RoofJoint, failed);
            for (int c = 0; c < R.RoofCellCount; c++)
            {
                bool wind = R.RoofCellWind[c];
                double cycle = wind ? R.WindCycle : R.DrawerCycle;
                foreach (var rule in new[] { Policy.Jumper, Policy.Sprint })
                    foreach (double v in rule == Policy.Sprint ? new[] { R.SprintSpeed, R.RunSpeed } : new[] { R.RunSpeed })
                    {
                        double least = 1;
                        float at = 0f;
                        for (int q = 0; q < JointPlaces; q++)
                        {
                            var spot = JointSpot(c, q);
                            int all = 0, go = 0;
                            for (double s = 0; s < cycle; s += .02)
                            {
                                all++;
                                if (CellGoes(c, spot.x, spot.z, t0 + s, v, RoofMargin(rule), Startup)) go++;
                            }
                            if ((double)go / all < least)
                            {
                                least = (double)go / all;
                                at = spot.x;
                            }
                        }
                        string name = "roof cell " + (c + 1) + " (" + (wind ? "jet " + (WindOf(c) + 1) : "drawer " + (DrawerOf(c) + 1)) + ") from its joint, " + rule
                                      + " at " + D(v, "0.0") + " m/s";
                        Log("  " + (least > 0 ? "ok   " : "FAIL ") + name + ": sets off from " + D(100 * least, "0") + " % of the " + (wind ? "jet's" : "drawer's")
                            + " cycle at the least of its places (x " + S(at, "0.0") + "; " + D(RoofMargin(rule), "0.00") + " s margins)");
                        if (!(least > 0)) failed.Add(name);
                    }
            }
            Log("  note roof: a blow carries a body " + D(R.WindDrift * R.WindBlowSeconds, "0.00") + " m of the walk's " + D(2 * R.RoofWalkHalf, "0")
                + " m; the careful bots' first place before a jet's cell stands " + S(JetHug, "0.0") + " m off its wall");
        }

        // R928 (spec v6 5): the scales simulated from level with the Rules' own targets and ScaleStep at the physics rate - empty
        // for the hop off a lip, and with one rider on the pan a bot hops off for the pans' hops - over two of their sways' common
        // periods after ScaleSettle s: the share of that time in which a careful bot at the floor's first place (RunUp short of its
        // edge, from standing) hops on (ScaleHopAhead) at its pace and margin. None: a lone careful bot would wait there for ever.
        // The crowd's weight - two riders on the take-off pan - is noted, not failed: ScaleStallBreak takes it.
        static void ScalesReachable(double t0, List<string> failed)
        {
            // A column's places stand on its line, the lips' middle (|x -+ ScalePanX| <= ScaleLipHalf open on both ledges).
            Reach("scales: a body on a column's line (m off the lip's middle, and its half) against the launch lip's half", R.BodyHalf
                  + Math.Abs(ScaleLine(R.ScaleEast) - R.ScalePanX), R.ScaleLipHalf, failed);
            foreach (int column in new[] { R.ScaleWest, R.ScaleEast })
                for (int floor = -1; floor <= 1; floor++)
                {
                    string hop = (column < 0 ? "west" : "east") + " column " + (floor < 0 ? "lip -> south pan" : floor == 0 ? "south pan -> north pan" : "north pan -> mint landing");
                    // R928: both careful bots time the scales at the sprint (ScaleHopFrom); the run's pace (stamina out) is noted.
                    foreach (var rule in new[] { Policy.Jumper, Policy.Sprint })
                        foreach (double v in new[] { R.SprintSpeed })
                        {
                            double share = ScaleShare(t0, column, floor, floor < 0 ? 0 : 1, v, RiseMargin(rule));
                            string name = "scales " + hop + ", " + rule + " at " + D(v, "0.0") + " m/s";
                            Log("  " + (share > 0 ? "ok   " : "FAIL ") + name + ": hops on " + D(100 * share, "0") + " % of the time ("
                                + (floor < 0 ? "the scales empty" : "a lone rider on the pan") + ", " + D(RiseMargin(rule), "0.00") + " m of rise to spare)");
                            if (!(share > 0)) failed.Add(name);
                        }
                    Log("  note scales " + hop + " at the run's pace (the stamina out): a Jumper hops on " + D(100 * ScaleShare(t0, column, floor, floor < 0 ? 0 : 1, R.RunSpeed, RiseMargin(Policy.Jumper)), "0")
                        + " % of the time, at no margin " + D(100 * ScaleShare(t0, column, floor, floor < 0 ? 0 : 1, R.RunSpeed, 0), "0") + " %");
                    if (floor >= 0)
                        Log("  note scales " + hop + " under two riders on the pan: a Jumper at the sprint hops on " + D(100 * ScaleShare(t0, column, floor, 2, R.SprintSpeed, RiseMargin(Policy.Jumper)), "0")
                            + " % of the time, at no margin " + D(100 * ScaleShare(t0, column, floor, 2, R.SprintSpeed, 0), "0")
                            + " % (a careful bot stalled " + S(ScaleStallBreak, "0") + " s drops its margin)");
                }
        }

        // The share of time (samples about 0.02 s apart) over 2 x ScaleSwayCommon s, after ScaleSettle s from level, in which a
        // bot at the first place of floor `floor` of `column` hops on at v with `margin`, `riders` riders on the pan it stands on.
        static double ScaleShare(double t0, int column, int floor, int riders, double v, double margin)
        {
            float dt = Mathf.Max(.005f, Time.fixedDeltaTime);
            var s = new ScaleState { Clock = t0 };
            if (floor == 0 && column < 0) s.SouthWest = riders;
            if (floor == 0 && column > 0) s.SouthEast = riders;
            if (floor == 1 && column < 0) s.NorthWest = riders;
            if (floor == 1 && column > 0) s.NorthEast = riders;
            StepScales(ref s, ScaleSettle, dt);
            var spot = ScaleSpot(column, floor, 0);
            double toTakeoff = Startup + Math.Max(0, FarEdge(column, floor, spot.x) - TakeoffEdge - spot.z) / v, gap = ScaleGap(floor, 0);
            int every = Mathf.Max(1, Mathf.RoundToInt(.02f / dt)), steps = Mathf.RoundToInt((float)(2 * ScaleSwayCommon / dt)), all = 0, go = 0;
            for (int i = 0; i < steps; i += every)
            {
                all++;
                if (ScaleHopAhead(s, column, floor, toTakeoff, gap, v, margin, out _)) go++;
                StepScales(ref s, every * dt, dt);
            }
            return all > 0 ? (double)go / all : 0;
        }

        // The ramp's rolls (v5 3.5, 4.5): a bar passes a standing body sooner than one jump's feet come down over its reach; and
        // every careful walking line (RollLine) is passed by its own lane's coins (R.CoinDodge off their plane) and stays out of
        // the other lanes' bars (half a log, its reach and a body). The bars on the slope are noted (no bot waits for them: a bar
        // no press clears staggers the bot).
        static void RampReachable(double t0, List<string> failed)
        {
            FeetOver(R.RollSmallDiameter + RollReach, out double feetUp, out double feetDown);
            Reach("rolls: a gold bar passing a standing body (s) against a jump's feet over its reach",
                  2 * (R.BodyHalf + R.RollSmallDiameter / 2 + RollReach) / R.RollSpeed, feetDown - feetUp, failed);
            for (int lane = 0; lane < rampRolls.Lanes; lane++)
            {
                double line = RollLine(rampRolls, lane, false), others = double.MaxValue;
                for (int o = 0; o < rampRolls.Lanes; o++)
                    if (o != lane) others = Math.Min(others, Math.Abs(line - rampRolls.LaneX(o)));
                Reach("ramp rolls: lane " + (lane + 1) + "'s careful line off its coins' plane (m)", R.CoinDodge, Math.Abs(line - rampRolls.LaneX(lane)), failed);
                Reach("ramp rolls: lane " + (lane + 1) + "'s careful line off the other lanes' bars (m)", R.RollSmallLength / 2 + RollReach + R.BodyHalf,
                      others, failed);
            }
            double zb = (R.RampZ0 + R.RampZ1) / 2;
            foreach (double v in new[] { R.RunSpeed, R.SprintSpeed })
            {
                var bar = new RollingSchedule.Roll { Time = t0 - (rampRolls.HoleZ - (zb + 3)) / R.RollSpeed, Lane = 0, Statue = false };
                Log("  note ramp bars at " + D(v, "0.0") + " m/s, met " + D(zb, "0.0") + " m on: "
                    + (BarPress(rampRolls, bar, zb, t0, v, out double lo, out double hi)
                        ? "jumped by a press " + D(lo - t0, "0.00") + "-" + D(hi - t0, "0.00") + " s on (" + D(hi - lo, "0.00") + " s of slack)"
                        : "no press clears one (the floor rises under the hop): it staggers the bot"));
            }
        }

        // The finale's (R927's Act 3 lines): the share of the round door's period from which the bot at its first place goes; and
        // that every tile's square is one a careful bot steps onto (from a square away) at some moment of BoardLookPatterns x 2
        // patterns.
        static void FinaleReachable(double t0, List<string> failed)
        {
            foreach (var rule in new[] { Policy.Jumper, Policy.Sprint })
                foreach (double v in rule == Policy.Sprint ? new[] { R.SprintSpeed, R.RunSpeed } : new[] { R.RunSpeed })
                {
                    string at = rule + " at " + D(v, "0.0") + " m/s";
                    int all = 0, go = 0;
                    for (double s = 0; s < R.DoorPeriod; s += .02)
                    {
                        all++;
                        if (RoundDoorGoes(DoorPlace(0).z, t0 + s, v, DoorMargin(rule), Startup)) go++;
                    }
                    Log("  " + (go > 0 ? "ok   " : "FAIL ") + "round door, " + at + ": through from standing at its first place from " + D(100.0 * go / all, "0")
                        + " % of its period (" + D(DoorMargin(rule), "0.0") + " s margins, before the closing warning)");
                    if (go == 0) failed.Add("round door, " + at);
                    double worst = 1;
                    string where = "";
                    for (int file = 1; file <= R.BoardFiles; file++)
                        for (int rank = 2; rank < R.BoardRanks; rank++)
                        {
                            int n = 0, good = 0;
                            for (double s = 0; s < 2 * R.BoardLookPatterns * R.BoardPeriod; s += .05)
                            {
                                n++;
                                if (R.BoardShutFor(file, rank, t0 + s) >= Startup + R.BoardSquare / v + BoardDwell(rule)) good++;
                            }
                            if ((double)good / n < worst)
                            {
                                worst = (double)good / n;
                                where = (char)('a' + file - 1) + rank.ToString();
                            }
                        }
                    Log("  " + (worst > 0 ? "ok   " : "FAIL ") + "board, " + at + ": every tile's square good to step onto from a square away (shut "
                        + D(BoardDwell(rule), "0.0") + " s past the bot's way there) for at least " + D(100 * worst, "0") + " % of the time (" + where + ")");
                    if (!(worst > 0)) failed.Add("board, " + at);
                }
        }

        // R929: each bot's latch rule at its piece's climb (7 rows of drawers, each punching once in its own hashed slots): its
        // LatchMargin, cut in 0.05 s steps while the soonest clear start on the five files (ClearIn at the bot's climb, the
        // Sprint's span with its lunges, for a latch LatchLag on) waits ClimbWaitMax s or more on average - sampled every
        // ClimbSampleStep s over ClimbSample s from t0 - and LatchSafe off if no file is ever clear even at no margin (it takes
        // hold at once, punches expected): logged, not failed; and the stamina each climb takes hold with, against the whole bar.
        const double ClimbSample = 200, ClimbSampleStep = .5, ClimbWaitMax = 3;

        static void ClimbRules(double t0, List<string> failed)
        {
            double h = R.FaceTop - R.FaceFoot, rook = ChessPieces.Stats(PieceKind.Rook).Climb;
            int samples = 0, blindPawn = 0, blindRook = 0, middle = R.ClimbFiles / 2;
            for (double s = 0; s < ClimbSample; s += ClimbSampleStep)
            {
                samples++;
                if (!R.ClimbPathClear(middle, t0 + s, R.ClimbUpSpeed, 0)) blindPawn++;
                if (!R.ClimbPathClear(middle, t0 + s, R.ClimbUpSpeed * rook, 0)) blindRook++;
            }
            Log("  note climb: " + R.ClimbRows + " rows x " + R.ClimbFiles + " files of " + D(R.ClimbCellTall, "0.0#") + " m drawers, " + D(h, "0.0") + " m; a pawn climbs it in "
                + D(R.ClimbSeconds(h, 1), "0.00") + " s on " + D(100 * R.ClimbStaminaShare(h, 1), "0") + " % of its stamina, a rook in " + D(R.ClimbSeconds(h, rook), "0.00")
                + " s on " + D(100 * R.ClimbStaminaShare(h, rook), "0") + " %; a blind latch on the middle file meets a punch " + D(100.0 * blindPawn / samples, "0") + " % of the time (a pawn), "
                + D(100.0 * blindRook / samples, "0") + " % (a rook)");
            foreach (var group in bots.GroupBy(b => b.Policy + " " + b.Piece))
            {
                var first = group.First();
                var rule = first.Policy == Policy.Sprint ? Policy.Sprint : Policy.Jumper;   // the Run's once it gives up being blind
                double nominal = LatchMargin(rule), margin = nominal;
                ClimbWait(first, margin, t0, out double now, out double mean, out double longest);
                while (margin > 0 && !(mean < ClimbWaitMax))
                {
                    margin = Math.Max(0, margin - .05);
                    ClimbWait(first, margin, t0, out now, out mean, out longest);
                }
                bool safe = !double.IsNaN(mean);
                foreach (var bot in group) { bot.LatchMargin = margin; bot.LatchSafe = safe; }
                double slow = ClimbSpeed(first), fast = LungeClimbSpeed(first);
                Log("  " + (safe && margin >= nominal - 1e-9 ? "ok   " : "cut  ") + "climb latch rule, " + group.Key + " (" + rule + "'s, climb " + D(slow, "0.00") + " m/s"
                    + (fast > slow ? ", lunging " + D(fast, "0.00") + " m/s" : "") + "): "
                    + (safe ? "the soonest clear start on the five files at " + D(margin, "0.00") + " s margins" + (margin < nominal - 1e-9 ? " (cut from " + D(nominal, "0.00") + ")" : "")
                              + " - at once " + D(100 * now, "0") + " % of the time, mean wait " + D(mean, "0.00") + " s, longest " + D(longest, "0.0") + " s"
                            : "no file ever clear of the punches: it takes hold at once (punches expected)"));
                Reach("climb stamina taken hold with (s of the bar), " + group.Key, StaminaNeed(first, rule), R.StaminaSeconds, failed);
            }
        }

        // Over ClimbSample s from t0 (ClimbSampleStep s apart): the share of moments some file is clear for the bot's latch at
        // once, the mean and the longest wait for its soonest clear start (ClearIn over the five files); mean NaN if none is.
        static void ClimbWait(Bot bot, double margin, double t0, out double now, out double mean, out double longest)
        {
            int n = 0, clear = 0;
            double sum = 0;
            bool any = false;
            longest = 0;
            for (double s = 0; s < ClimbSample; s += ClimbSampleStep)
            {
                double best = R.ClimbCellSlot;
                for (int f = 0; f < R.ClimbFiles && best > 0; f++) best = Math.Min(best, ClearIn(bot, f, t0 + s + LatchLag, margin));
                n++;
                if (best <= 0) clear++;
                if (best < R.ClimbCellSlot) any = true;
                sum += best;
                longest = Math.Max(longest, best);
            }
            now = n > 0 ? (double)clear / n : 0;
            mean = any ? sum / n : double.NaN;
        }

        static void Reach(string what, double threshold, double max, List<string> failed)
        {
            bool ok = threshold <= max;
            Log("  " + (ok ? "ok   " : "FAIL ") + what + ": threshold " + D(threshold, "0.000") + ", max " + D(max, "0.000"));
            if (!ok) failed.Add(what);
        }

        // ------------------------------------------------------------------ records

        static void EndRun(float now)
        {
            FlushHits(now, true);
            float leader = float.NaN;
            Bot first = null;
            foreach (var bot in bots)
            {
                CloseVisit(bot, bot.Done ? bot.FinishedAt : now);
                if (bot.Stage == ClimbStage.Wall || bot.Stage == ClimbStage.Top)
                    EndClimb(bot, "unfinished", bot.Hips != null ? Local(bot.Hips.position) : Vector3.zero, now);
                // R958: a dodge still under way was not hit by its shot; the time down after a guard's hit ends with the run.
                EndDodge(bot, true, now);
                CloseGuardDown(bot, now);
                var c = MakeCrossing(bot);
                crossings.Add(c);
                if (c.Finished && (float.IsNaN(leader) || c.Seconds < leader)) { leader = c.Seconds; first = bot; }
                crossingRows.Append(string.Join(",",
                    run + 1, seed, bot.Index + 1, bot.Policy, bot.Piece, c.Lane, c.Finished ? 1 : 0, c.Finished ? F(c.Seconds) : "", bot.Downs, bot.Staggers,
                    bot.Falls, bot.Respawns, c.Unrecovered, F(bot.Lost), bot.Stuck, bot.Flung, bot.Pinned, bot.GaveUpCount, ProbeName, F(bot.MaxSpeed),
                    F(bot.MaxRise), F(bot.Alone),
                    c.FallsIn(R.BeatCoins), bot.PistonFalls, F(c.Waited("coin")), F(c.Waited("gem")), c.DownsOf("gem"), c.DownsOfKind("gem " + R.GemName[0]),
                    c.DownsOfKind("gem " + R.GemName[1]), c.DownsOfKind("gem " + R.GemName[2]),
                    F(c.Waited("hammer1")), F(c.Waited("hammer2")), F(c.Waited(CoinTurn)), c.DownsOf("hammer"), bot.HammerDouble, bot.CellStop ? 1 : 0,
                    bot.BridgeHops, c.FallsIn(R.BeatBridge), bot.BridgeBreaks,
                    F(c.Waited("climb")), bot.ClimbTries, F(bot.ClimbSeconds), bot.Punches, F(bot.ClimbStamina), F(bot.TopStamina), bot.Lunges, bot.TopoutFails,
                    bot.LatchMisses, bot.PunchDowns,
                    F(c.Waited("drawer")), F(c.Waited("wind")), F(c.Waited("drop")), c.DownsOf("drawer"), bot.WindBlowOffs, c.FallsIn(R.BeatRoof),
                    c.ScaleColumn, F(c.Waited("scales")), F(bot.ScaleStall), bot.ScaleHops, c.FallsIn(R.BeatScales),
                    c.DownsOf("ramp"), c.StaggersOf("ramp"), bot.RampJumps,
                    F(c.Waited("round door")), c.StaggersOf("round door"), bot.RoundDoorPins, F(c.Waited("board")), c.FallsIn(R.BeatBoard),
                    bot.BoardSidesteps, bot.TileLetThroughs,
                    c.GuardTracked, c.GuardShots, c.GuardHits, c.GuardFalls, c.GuardDodges, c.GuardDodged, c.GuardDodgeHops, F(c.Waited(GuardWait)),
                    F(c.GuardDown))).Append('\n');
                foreach (var visit in bot.Visits)
                    beatRows.Append(string.Join(",", run + 1, bot.Index + 1, BeatName(visit.Beat), F(visit.In), F(visit.Out), visit.Downs, visit.Falls,
                                                F(visit.Waits), ProbeName, bot.Policy, bot.Piece, visit.Hits, F(visit.Lost), visit.GuardHits,
                                                F(visit.GuardDown))).Append('\n');
                bot.Running = false;
                bot.Driver.SetCommand(default);
            }
            leaders.Add(leader);
            File.AppendAllText(Path.Combine(Folder, CrossingsFile), crossingRows.ToString());
            File.AppendAllText(Path.Combine(Folder, BeatsFile), beatRows.ToString());
            File.AppendAllText(Path.Combine(Folder, ClimbsFile), climbRows.ToString());
            File.AppendAllText(Path.Combine(Folder, HitsFile), hitRows.ToString());
            File.AppendAllText(Path.Combine(Folder, TraceFile), traceRows.ToString());
            crossingRows.Clear(); beatRows.Clear(); climbRows.Clear(); hitRows.Clear(); traceRows.Clear();
            var mine = crossings.Where(c => c.Run == run).ToList();
            Log("Run " + (run + 1) + ": " + mine.Count(c => c.Finished) + " of " + mine.Count + " through, leader "
                + (first != null ? S(leader) + " s (bot " + (first.Index + 1) + ", " + first.Policy + ")" : "none")
                + ", knockdowns " + mine.Sum(c => c.Downs) + ", falls " + mine.Sum(c => c.Falls) + ", punches " + mine.Sum(c => c.Punches)
                + ", stuck " + mine.Sum(c => c.Stuck) + ", flung " + mine.Sum(c => c.Flung) + ", pinned " + mine.Sum(c => c.Pinned)
                + (guards != null ? ", guards' shots at a bot " + mine.Sum(c => c.GuardShots) + " (hits " + mine.Sum(c => c.GuardHits) + ", dodges "
                                    + mine.Sum(c => c.GuardDodges) + ")" : ""));
        }

        static Crossing MakeCrossing(Bot bot)
        {
            var sums = new Dictionary<int, BeatVisit>();
            foreach (var visit in bot.Visits)
            {
                if (!sums.TryGetValue(visit.Beat, out var sum)) sums[visit.Beat] = sum = new BeatVisit { Beat = visit.Beat, In = visit.In };
                if (!float.IsNaN(visit.Out)) sum.Out = visit.Out;
                sum.Downs += visit.Downs;
                sum.Falls += visit.Falls;
                sum.Waits += visit.Waits;
                sum.Lost += visit.Lost;
                sum.Hits += visit.Hits;
                sum.GuardHits += visit.GuardHits;
                sum.GuardDown += visit.GuardDown;
            }
            bool coins = bot.Met.Contains(Step.Towers), pans = bot.Met.Contains(Step.Scales);
            return new Crossing
            {
                Run = run, Bot = bot.Index, Policy = bot.Policy, Piece = bot.Piece,
                Lane = coins ? (bot.Lane > 0f ? "E" : "W") : "",
                ScaleColumn = pans && bot.ScaleCol != 0 ? (bot.ScaleCol < 0 ? "W" : "E") : "",
                Finished = bot.Done, Seconds = bot.Done ? bot.FinishedAt - bot.Started : float.NaN,
                Downs = bot.Downs, Falls = bot.Falls, Stuck = bot.Stuck, Flung = bot.Flung, Pinned = bot.Pinned, Unrecovered = bot.Falls - bot.Recovered,
                PistonFalls = bot.PistonFalls, HammerDouble = bot.HammerDouble, ClimbTries = bot.ClimbTries, Punches = bot.Punches,
                TopoutFails = bot.TopoutFails, LatchMisses = bot.LatchMisses, RoundDoorPins = bot.RoundDoorPins, RampJumps = bot.RampJumps,
                BoardSidesteps = bot.BoardSidesteps, TileLetThroughs = bot.TileLetThroughs, BridgeHops = bot.BridgeHops, ScaleHops = bot.ScaleHops,
                WindBlowOffs = bot.WindBlowOffs, ScaleStall = bot.ScaleStall, ScaleDives = bot.ScaleDives, ScaleLandings = bot.ScaleLandings,
                BothHammers = bot.DownByHammer0 && bot.DownByHammer1, CellStop = bot.CellStop,
                ClimbSeconds = bot.ClimbSeconds, ClimbStamina = bot.ClimbStamina, TopStamina = bot.TopStamina, BridgeBreaks = bot.BridgeBreaks,
                PunchDowns = bot.PunchDowns,
                GuardTracked = bot.GuardTracked, GuardShots = bot.GuardShots, GuardHits = bot.GuardHits, GuardFalls = bot.GuardFalls,
                GuardDodges = bot.GuardDodges, GuardDodged = bot.GuardDodged, GuardDodgeHops = bot.GuardDodgeHops, GuardDown = bot.GuardDown,
                DownsBy = new Dictionary<string, int>(bot.DownsBy), StaggersBy = new Dictionary<string, int>(bot.StaggersBy),
                WaitBy = new Dictionary<string, float>(bot.WaitBy), FallsAt = new Dictionary<int, int>(bot.FallsAt), Met = new HashSet<Step>(bot.Met),
                DownLog = new List<KeyValuePair<string, float>>(bot.DownLog), Beats = sums,
            };
        }

        // hits.csv rows, each written 1.5 s after the hit with how far back (along -z) it pushed the bot.
        static void FlushHits(float now, bool all)
        {
            int kept = 0;
            for (int i = 0; i < pendingHits.Count; i++)
            {
                var hit = pendingHits[i];
                if (hit.Bot.Hips != null && !hit.Bot.FallPending) hit.MinZ = Mathf.Min(hit.MinZ, Local(hit.Bot.Hips.position).z);
                if (!all && now - hit.At < 1.5f)
                {
                    pendingHits[kept++] = hit;
                    continue;
                }
                float back = hit.Z - hit.MinZ;
                hitRows.Append(hit.Row).Append(',').Append(F(back)).Append('\n');
                if (hit.HammerDown) hammerBacks.Add(new KeyValuePair<PieceKind, float>(hit.Bot.Piece, back));
            }
            pendingHits.RemoveRange(kept, pendingHits.Count - kept);
        }

        static void Trace(Bot bot, Vector3 p, Vector3 dir, bool jump, float now, Step step)
        {
            var v = LocalDir(bot.Hips.linearVelocity);
            float tilt = Vector3.Angle(bot.Hips.transform.up, sectionRoot.up);
            float ground = float.IsNaN(bot.Ground) ? float.NaN : p.y - bot.Ground;
            traceRows.Append(string.Join(",", ProbeName, bot.Index + 1, bot.Policy, F(now - bot.Started), F(p.x), F(p.y), F(p.z), F(v.x), F(v.y), F(v.z),
                                         F(tilt), F(ground), bot.Feet ? 1 : 0, F(dir.x), F(dir.z), jump ? 1 : 0, bot.Waiting ? 1 : 0, run + 1, bot.Piece,
                                         BeatName(bot.Visit != null ? bot.Visit.Beat : -1), step, "", "", "", "", "",
                                         bot.Grab ? 1 : 0, PawnClimbing(bot) ? 1 : 0, F(Stamina(bot)))).Append('\n');
        }

        // A coin jump's take-off (metres to the edge), landing (how far inside the top it came down, and the jump's length) or
        // fall, in every run.
        static void JumpRow(Bot bot, string what, Vector3 p, int from, int to, float edge, float length, float now)
        {
            var v = bot.Hips != null ? LocalDir(bot.Hips.linearVelocity) : Vector3.zero;
            traceRows.Append(string.Join(",", ProbeName, bot.Index + 1, bot.Policy, F(now - bot.Started), F(p.x), F(p.y), F(p.z), F(v.x), F(v.y), F(v.z),
                                         "", "", bot.Feet ? 1 : 0, "", "", what == "takeoff" ? 1 : 0, 0, run + 1, bot.Piece,
                                         BeatName(bot.Visit != null ? bot.Visit.Beat : -1), Step.Towers, what, from, to, F(edge), F(length), "", "", "")).Append('\n');
        }

        static void Anomaly(Bot bot, string what)
        {
            var p = bot.Hips != null ? Local(bot.Hips.position) : Vector3.zero;
            string line = "run " + (run + 1) + " bot " + (bot.Index + 1) + " (" + bot.Policy + ", " + bot.Piece + ") at " + V(p) + " in "
                          + BeatName(bot.Visit != null ? bot.Visit.Beat : -1) + ": " + what;
            anomalies.Add(line);
            Log("ANOMALY " + line);
        }

        // What solid things are within 1.5 m (for a stuck bot): what it may be caught on.
        static string Near(Vector3 world)
        {
            var names = Physics.OverlapSphere(world, 1.5f, ~0, QueryTriggerInteraction.Ignore)
                .Where(c => c.GetComponentInParent<ICharacterDriver>() == null).Select(c => c.name).Distinct().Take(5).ToArray();
            return names.Length > 0 ? string.Join(", ", names) : "nothing solid (other pawns?)";
        }

        // ------------------------------------------------------------------ the body

        // How high the hips' ground is (section frame): the nearest solid thing under them that is not a pawn, NaN within 3 m none.
        static float GroundY(Vector3 hips)
        {
            int n = Physics.RaycastNonAlloc(hips + sectionRoot.up * .1f, -sectionRoot.up, under, 3f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue, y = float.NaN;
            for (int i = 0; i < n; i++)
            {
                if (under[i].collider.GetComponentInParent<ICharacterDriver>() != null || under[i].distance >= best) continue;
                best = under[i].distance;
                y = Local(under[i].point).y;
            }
            return y;
        }

        // On its feet on something (the yard's test): not in the air (the hips over 0.8 m above whatever is under them, or
        // rising or falling fast), not knocked down or getting up, and not lying (tilted over 60 degrees with the hips low).
        static bool OnFeet(Bot bot)
        {
            if (bot.Hips == null || Mathf.Abs(bot.Hips.linearVelocity.y) > 2.5f) return false;
            if (bot.Driver is IMiniGamePawn pawn && pawn.Down) return false;
            var from = bot.Hips.position + Vector3.up * .1f;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, under, 1.2f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
                if (under[i].collider.GetComponentInParent<ICharacterDriver>() == null) best = Mathf.Min(best, under[i].distance - .1f);
            if (best > .8f) return false;
            bool lying = Vector3.Angle(bot.Hips.transform.up, Vector3.up) > 60f && best < .31f;
            return !lying;
        }

        static float Fl(double v) => (float)v;
        static Vector3 Local(Vector3 world) => sectionRoot.InverseTransformPoint(world);
        static Vector3 World(Vector3 local) => sectionRoot.TransformPoint(local);
        static Vector3 WorldDir(Vector3 local) => sectionRoot.TransformDirection(local);
        static Vector3 LocalDir(Vector3 world) => sectionRoot.InverseTransformDirection(world);
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static Vector3 Toward(Vector3 from, Vector3 to)
        {
            var d = Flat(to - from);
            return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.zero;
        }

        // ------------------------------------------------------------------ pictures

        // One fixed view per beat, the first time a bot enters it in the first run, and a view from above (under the roofs).
        static void SchedulePicture(int beat)
        {
            if (!View(beat, out string name, out var eye, out var target)) return;
            Later(1f, () => Picture(name, eye, target, 60f, .1f));
        }

        // R928: every eye inside the hall (x HallX0..HallX1, under its roof), the mint hall (|x| < MintHallHalf, under MintHallTop)
        // or the corridor of the board and the runout (under BoardWallTop), looking along the way at its beat's device.
        // R929: every height from the Rules' tiers (R928's views over 0 / 4 / 8 / 6 / 8, kept as their offsets).
        static bool View(int beat, out string name, out Vector3 eye, out Vector3 target)
        {
            float ground = Fl(R.Ground), gallery = Fl(R.Gallery), roof = Fl(R.Roof), terrace = Fl(R.Terrace), finale = Fl(R.Finale);
            switch (beat)
            {
                case R.BeatForecourt: name = "beatA_forecourt"; eye = new Vector3(0f, ground + 9f, -8f); target = new Vector3(0f, ground, 12f); return true;
                case R.BeatCoins: name = "beatB_coins"; eye = new Vector3(10f, ground + 11f, 16f); target = new Vector3(0f, ground + 2f, 38f); return true;
                case R.BeatJ1: name = "beatC_j1"; eye = new Vector3(-6f, gallery + 7f, 52f); target = new Vector3(0f, gallery, 64f); return true;
                case R.BeatBridge: name = "beatD_bridge"; eye = new Vector3(8f, gallery + 8f, 64f); target = new Vector3(0f, gallery, 80f); return true;
                case R.BeatClimb:   // the 7-row face, from its middle's height and a little over its top
                    name = "beatE_climb"; eye = new Vector3(-8f, Fl(R.FaceTop) + 1f, 90f); target = new Vector3(0f, Fl((R.FaceFoot + R.FaceTop) / 2), 100f); return true;
                case R.BeatRoof: name = "beatF_roof"; eye = new Vector3(8f, roof + 6f, 100f); target = new Vector3(0f, roof, 114f); return true;
                case R.BeatTerrace: name = "beatG_terrace"; eye = new Vector3(8f, terrace + 6f, 120f); target = new Vector3(0f, terrace, 130f); return true;
                case R.BeatScales: name = "beatH_scales"; eye = new Vector3(10f, terrace + 7f, 128f); target = new Vector3(0f, terrace, 140f); return true;
                case R.BeatMintLanding: name = "beatI_mintlanding"; eye = new Vector3(0f, terrace + 6f, 138f); target = new Vector3(0f, terrace, 152f); return true;
                case R.BeatRamp: name = "beatJ_ramp"; eye = new Vector3(0f, terrace + 6f, 150f); target = new Vector3(0f, (terrace + finale) / 2f, 162f); return true;
                case R.BeatBalcony: name = "beatK_balcony"; eye = new Vector3(0f, finale + 6f, 160f); target = new Vector3(0f, finale + 1f, 171f); return true;
                case R.BeatBoard: name = "beatL_board"; eye = new Vector3(0f, finale + 5f, 172.6f); target = new Vector3(0f, finale, 180f); return true;
                case R.BeatRunout: name = "beatM_runout"; eye = new Vector3(0f, finale + 5f, 185f); target = new Vector3(0f, finale + 1f, 196f); return true;
                default: name = null; eye = target = Vector3.zero; return false;
            }
        }

        static void Later(float after, Action shot)
        {
            float at = Time.time + after;
            EditorApplication.CallbackFunction wait = null;
            wait = () =>
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= wait; return; }
                if (Time.time < at) return;
                EditorApplication.update -= wait;
                pictures.Enqueue(shot);
            };
            EditorApplication.update += wait;
        }

        // A view in the section frame; `near` clips what is between the eye and the course (the roofs, from above).
        static void Picture(string name, Vector3 eyeLocal, Vector3 targetLocal, float fieldOfView, float near)
        {
            if (NoCapture || captureCamera == null || sectionRoot == null) return;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Log("NOT RUN: capture " + name + " (null graphics device)"); return; }
            const int width = 1600, height = 1000;
            var eye = World(eyeLocal);
            var look = World(targetLocal) - eye;
            captureCamera.transform.position = eye;
            captureCamera.transform.rotation = Quaternion.LookRotation(look, Mathf.Abs(Vector3.Dot(look.normalized, Vector3.up)) > .99f ? sectionRoot.forward : Vector3.up);
            captureCamera.orthographic = false;
            captureCamera.fieldOfView = fieldOfView;
            captureCamera.nearClipPlane = near;
            captureCamera.farClipPlane = near + 500f;
            captureCamera.aspect = (float)width / height;
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            Texture2D picture = null;
            try
            {
                texture.Create();
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (GraphicsSettings.currentRenderPipeline != null)
                {
                    if (!RenderPipeline.SupportsRenderRequest(captureCamera, request)) { Log("NOT RUN: capture " + name + " (render request unsupported)"); return; }
                    RenderPipeline.SubmitRenderRequest(captureCamera, request);
                }
                else { captureCamera.targetTexture = texture; captureCamera.Render(); captureCamera.targetTexture = null; }
                RenderTexture.active = texture;
                picture = new Texture2D(width, height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                picture.Apply();
                string path = Path.Combine(Folder, name + ".png");
                File.WriteAllBytes(path, picture.EncodeToPNG());
                Log("Captured " + path + " at run time " + S(Time.time - runBegan) + " s");
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release(); Object.DestroyImmediate(texture);
                captureCamera.nearClipPlane = .1f;
                captureCamera.farClipPlane = 500f;
            }
        }

        // ------------------------------------------------------------------ the report

        static void Finish()
        {
            Log("");
            Log("RESULTS: probe " + ProbeName + ", " + runs + " run(s) x " + BotCount + " bots, seed " + seed + ", pieces " + (mix ? "mix" : "pawn")
                + ", " + S(limit, "0") + " s a run (" + crossings.Count + " crossings)");
            Summary();
            BeatTable();
            Climbs();
            Waits();
            Acceptance();
            CarefulModel();
            Log("Anomalies: " + anomalies.Count);
            foreach (var a in anomalies) Log("  " + a);
            foreach (var e in errors) Log("ERROR logged in Play: " + e.Split('\n')[0]);
            int code = errors.Count == 0 ? 0 : 1;
            Log("Bot test result: " + (code == 0 ? "DONE" : "DONE with " + errors.Count + " errors in Play") + " (bot proxies; read the acceptance lines above)");
            CourseSkills.PawnRush = false;
            StopPlay(code);
        }

        static void Summary()
        {
            foreach (var policy in new Policy?[] { null, Policy.Run, Policy.Sprint, Policy.Jumper })
            {
                var set = crossings.Where(c => policy == null || c.Policy == policy).ToList();
                if (set.Count == 0) continue;
                var done = set.Where(c => c.Finished).Select(c => c.Seconds).ToList();
                Log("  " + (policy == null ? "all" : policy.ToString()).PadRight(7) + " through " + Pct(done.Count, set.Count)
                    + (done.Count > 0 ? ", seconds median " + S(Median(done)) + " (" + S(done.Min()) + "-" + S(done.Max()) + ")" : "")
                    + ", knockdowns per crossing " + S((float)set.Sum(c => c.Downs) / set.Count, "0.00") + ", falls per crossing "
                    + S((float)set.Sum(c => c.Falls) / set.Count, "0.00") + ", unrecovered falls " + set.Sum(c => c.Unrecovered)
                    + ", stuck " + set.Sum(c => c.Stuck) + ", flung " + set.Sum(c => c.Flung) + ", pinned " + set.Sum(c => c.Pinned));
            }
            Log("  leader per run: " + string.Join(", ", leaders.Select((l, i) => "run " + (i + 1) + " " + S(l) + " s")));
            GuardSummary();
        }

        // R958: the coin field's guards by policy, per crossing that met the coins: the rounds that followed the bot, the shots at
        // it, the hits (and the share of crossings hit), the falls into the pit within GuardFallWindow s of a hit, the dodges
        // tried, worked (of the tried: that shot missed) and the hops on among them, the seconds held aside off a shot's line
        // and down after a hit.
        static void GuardSummary()
        {
            if (guards == null) return;
            foreach (var policy in new Policy?[] { null, Policy.Run, Policy.Sprint, Policy.Jumper })
            {
                var set = Met(crossings.Where(c => policy == null || c.Policy == policy).ToList(), Step.Towers);
                if (set.Count == 0) continue;
                int tried = set.Sum(c => c.GuardDodges);
                Log("  " + ("guards, " + (policy == null ? "all" : policy.ToString()) + ":").PadRight(16) + "per crossing over the coins tracked " + Per(set, c => c.GuardTracked)
                    + ", shot at " + Per(set, c => c.GuardShots) + ", hit " + Per(set, c => c.GuardHits) + " (crossings hit " + Pct(set.Count(c => c.GuardHits > 0), set.Count)
                    + "), into the pit within " + S(GuardFallWindow, "0") + " s of a hit " + Per(set, c => c.GuardFalls) + "; dodges tried " + Per(set, c => c.GuardDodges)
                    + ", worked " + Per(set, c => c.GuardDodged) + " (" + Pct(set.Sum(c => c.GuardDodged), tried) + " of the tried, the hop on "
                    + Pct(set.Sum(c => c.GuardDodgeHops), tried) + "); held aside " + S(Mean(set.Select(c => c.Waited(GuardWait))), "0.0") + " s, down after a hit "
                    + S(Mean(set.Select(c => c.GuardDown)), "0.0") + " s (n " + set.Count + ")");
            }
        }

        static string Per(List<Crossing> set, Func<Crossing, int> count) => set.Count == 0 ? "-" : S((float)set.Sum(count) / set.Count, "0.00");

        // Per beat (the Rules' order, spec v6 1's A..M): the crossings that entered it, the median time from the first entry to
        // the last exit (all, and by policy), the shares with a knockdown or a fall there, the hits, the waits (all, and by
        // policy) and the time lost to falls.
        static readonly Policy[] Policies = { Policy.Run, Policy.Sprint, Policy.Jumper };

        static void BeatTable()
        {
            Log("Beats (share of the crossings that entered each beat; seconds from its first entry to its last exit, waits and falls in; Run / Sprint / Jumper):");
            var order = Enumerable.Range(0, R.BeatName.Length).Concat(crossings.SelectMany(c => c.Beats.Keys).Distinct().Where(b => b < 0 || b >= R.BeatName.Length));
            foreach (int beat in order)
            {
                var set = Visited(crossings, beat);
                if (set.Count == 0) continue;
                string times = string.Join(" / ", Policies.Select(p => S(Median(set.Where(c => c.Policy == p).Select(c => Duration(At(c, beat)))))));
                string waits = string.Join(" / ", Policies.Select(p => S(Mean(set.Where(c => c.Policy == p).Select(c => At(c, beat).Waits)))));
                // R958: where the guards hit (the coins), their hits and the seconds down after them, all and by policy.
                int guardHits = set.Sum(c => At(c, beat).GuardHits);
                string guardDown = string.Join(" / ", Policies.Select(p => S(set.Where(c => c.Policy == p).Sum(c => At(c, beat).GuardDown))));
                Log("  " + BeatName(beat).PadRight(11) + " " + set.Count + " crossings, median " + S(Median(set.Select(c => Duration(At(c, beat))))) + " s (" + times + ")"
                    + ", knocked down " + Pct(set.Count(c => At(c, beat).Downs > 0), set.Count) + ", fell " + Pct(set.Count(c => At(c, beat).Falls > 0), set.Count)
                    + ", hits " + set.Sum(c => At(c, beat).Hits) + ", waits mean " + S(Mean(set.Select(c => At(c, beat).Waits))) + " s (" + waits + ")"
                    + ", time lost to falls " + S(set.Sum(c => At(c, beat).Lost)) + " s"
                    + (guardHits > 0 ? "; the guards' hits " + guardHits + ", time down after them " + S(set.Sum(c => At(c, beat).GuardDown)) + " s (" + guardDown + ")" : ""));
            }
            // Each device's knockdowns, and which of its parts gave them (gem ruby / emerald / diamond, hammer 1 / 2, drawer 1..3).
            var kinds = crossings.SelectMany(c => c.DownLog).GroupBy(d => d.Key).OrderBy(g => g.Key)
                                 .Select(g => new KeyValuePair<string, int>(g.Key, g.Count())).ToList();
            var by = crossings.SelectMany(c => c.DownsBy).GroupBy(p => p.Key).Select(g =>
            {
                var parts = kinds.Where(k => Device(k.Key) == g.Key && k.Key != g.Key).Select(k => k.Key + " " + k.Value).ToList();
                return g.Key + " " + g.Sum(p => p.Value) + (parts.Count > 0 ? " (" + string.Join(", ", parts) + ")" : "");
            }).ToList();
            if (by.Count > 0) Log("  knockdowns by device: " + string.Join(", ", by));
        }

        // The climb face (information; climbs.csv has every latch): per policy the latches and how they ended, the lamp and the
        // clear-path rule at each latch, the stamina taken hold with and left at the top, the seconds of the climbs that topped
        // out and the lunges; R929 the rows the punches came from (0 at the foot) and the drops they floored; per crossing that
        // met the face, the tries and the punched share.
        static void Climbs()
        {
            if (climbs.Count == 0) return;
            Log("Climb face (information; every latch is a climbs.csv row; rows 0..6 from the foot, " + D(R.FaceTop - R.FaceFoot, "0.0") + " m):");
            foreach (var policy in Policies)
            {
                var set = climbs.Where(c => c.Policy == policy).ToList();
                if (set.Count == 0) continue;
                var outcomes = set.GroupBy(c => c.Outcome).OrderByDescending(g => g.Count()).Select(g => g.Key + " " + g.Count());
                var tops = set.Where(c => c.Outcome == "top").Select(c => c.Seconds).ToList();
                var met = crossings.Where(c => c.Policy == policy && c.ClimbTries > 0).ToList();
                var punched = set.Where(c => c.PunchRow >= 0).ToList();
                Log("  " + policy.ToString().PadRight(7) + " " + set.Count + " latches (" + string.Join(", ", outcomes) + "); on the Go lamp "
                    + Pct(set.Count(c => c.Lamp == R.Cue.Go), set.Count) + ", climb clear of every punch (no margin) " + Pct(set.Count(c => c.Safe), set.Count)
                    + "; stamina at the latch median " + Pct100(Median(set.Select(c => c.Stamina))) + ", at the top " + Pct100(Median(set.Select(c => c.TopStamina)))
                    + "; tops " + (tops.Count > 0 ? S(Median(tops), "0.00") + " s median (" + S(tops.Min(), "0.00") + "-" + S(tops.Max(), "0.00") + ")" : "none")
                    + "; lunges per latch " + S(set.Count(c => c.Lunges >= 0) > 0 ? (float)set.Where(c => c.Lunges >= 0).Average(c => c.Lunges) : float.NaN, "0.0")
                    + "; tries per crossing " + S(met.Count > 0 ? (float)met.Average(c => c.ClimbTries) : float.NaN, "0.00")
                    + ", punched " + Pct(met.Count(c => c.Punches > 0), met.Count) + " (n " + met.Count + ")");
                if (punched.Count > 0)
                    Log("          punched from rows " + string.Join(" / ", Enumerable.Range(0, R.ClimbRows).Select(r => punched.Count(c => c.PunchRow == r).ToString()))
                        + " (rows 0..6); floored where it came down " + punched.Count(c => c.LandingDown) + " of " + punched.Count);
            }
            Log("  latches that never took within " + S(LatchTimeout, "0.0") + " s of Grab and into the face (tried again from the foot): "
                + crossings.Sum(c => c.LatchMisses) + "; top-outs that failed: " + crossings.Sum(c => c.TopoutFails));
        }

        // The waits by kind (Wait's), each over the crossings that met its device (Met, R927 R-F3): mean seconds per crossing.
        static readonly (string Kind, Step Device)[] WaitKinds =
        {
            ("coin", Step.Towers), ("gem", Step.Towers), (GuardWait, Step.Towers), ("hammer1", Step.Hammer), ("hammer2", Step.Hammer), (CoinTurn, Step.Hammer),
            ("climb", Step.Climb),
            ("drawer", Step.Cell), ("wind", Step.Cell), ("drop", Step.Drop), ("scales", Step.Scales), ("round door", Step.VaultDoor),
            ("board", Step.Board),
        };

        static void Waits()
        {
            Log("Waits (mean seconds per crossing that met the device):");
            foreach (var policy in Policies)
            {
                var set = Of(crossings, policy);
                if (set.Count == 0) continue;
                var parts = new List<string>();
                foreach (var w in WaitKinds)
                {
                    var met = Met(set, w.Device);
                    if (met.Count > 0) parts.Add(w.Kind + " " + S(Mean(met.Select(c => c.Waited(w.Kind)))));
                }
                Log("  " + policy.ToString().PadRight(7) + " " + (parts.Count > 0 ? string.Join(", ", parts) : "no device met"));
            }
        }

        static void Acceptance()
        {
            var all = crossings;
            bool whole = probe == Probe.Full;
            const float inf = float.PositiveInfinity;
            Log("");
            Log("ACCEPTANCE (spec v6 7, written before running; bot proxies: [in] inside the range, [OUT] outside it, [n/a] not met in this probe - "
                + "a device's lines count only the crossings that met it; the times are 'full''s with pawns, the scales' lines 'full''s (the bots spread out: "
                + "alone) and 'scales''s (twelve together))");
            // Global.
            Check("stuck", all.Sum(c => c.Stuck), 0, 0, "", all.Count);
            Check("flung", all.Sum(c => c.Flung), 0, 0, "", all.Count);
            Check("pinned", all.Sum(c => c.Pinned), 0, 0, "", all.Count);
            Check("unrecovered falls", all.Sum(c => c.Unrecovered), 0, 0, "", all.Count);
            Check("Play errors", errors.Count, 0, 0, "", 1);
            if (probe != Probe.ScalesJump)   // R928: jumping without the dive nobody is meant through
                Check("crossings through within " + S(limit, "0") + " s", Share(all, c => c.Finished), 95, inf, " %", all.Count);
            if (whole)
            {
                for (int r = 0; r < leaders.Count; r++) Check("full: run " + (r + 1) + " leader", leaders[r], 85, 105, " s", float.IsNaN(leaders[r]) ? 0 : 1);
                var through = all.Where(c => c.Finished).Select(c => c.Seconds).ToList();
                Check("full: median of all finishers", Median(through), 115, 140, " s", through.Count);
            }
            // R928: the regroup floors between the devices, quiet by design (R927's lines, at v6's beats).
            foreach (int quiet in new[] { R.BeatForecourt, R.BeatJ1, R.BeatTerrace, R.BeatMintLanding, R.BeatRunout })
            {
                var set = Visited(all, quiet);
                Check(BeatName(quiet) + ": hits", set.Sum(c => At(c, quiet).Hits), 0, 0, "", set.Count);
                Check(BeatName(quiet) + ": falls", set.Sum(c => At(c, quiet).Falls), 0, 0, "", set.Count);
            }

            // B the coins and the gems.
            var coins = Met(all, Step.Towers);
            Check("coins: Jumper crossings with a fall", Share(Of(coins, Policy.Jumper), c => c.FallsIn(R.BeatCoins) > 0), 10, 35, " %", Of(coins, Policy.Jumper).Count);
            Check("coins: Run crossings with a fall", Share(Of(coins, Policy.Run), c => c.FallsIn(R.BeatCoins) > 0), 40, inf, " %", Of(coins, Policy.Run).Count);
            Check("gems: Jumper crossings knocked down by a gem", Share(Of(coins, Policy.Jumper), c => c.DownsOf("gem") > 0), -inf, 15, " %", Of(coins, Policy.Jumper).Count);
            Check("gems: Run crossings knocked down by a gem", Share(Of(coins, Policy.Run), c => c.DownsOf("gem") > 0), 30, inf, " %", Of(coins, Policy.Run).Count);
            foreach (var policy in Policies)
            {
                var set = Of(coins, policy);
                if (set.Count == 0) continue;
                Log("  [info] coins, " + policy + ": crossings with a fall " + Pct(set.Count(c => c.FallsIn(R.BeatCoins) > 0), set.Count)
                    + ", with a fall from the rest on (the pistons' rows, the emerald's and the diamond's gaps) " + Pct(set.Count(c => c.PistonFalls > 0), set.Count)
                    + "; knocked down by the " + string.Join(" / ", R.GemName) + " "
                    + string.Join(" / ", R.GemName.Select(g => Pct(set.Count(c => c.DownsOfKind("gem " + g) > 0), set.Count)))
                    + "; waits for the pistons " + S(Mean(set.Select(c => c.Waited("coin")))) + " s, for the gems " + S(Mean(set.Select(c => c.Waited("gem"))))
                    + " s" + (guards != null ? "; knocked down by a guard " + Pct(set.Count(c => c.DownsOf("guard") > 0), set.Count) + ", into the pit after a guard's hit "
                                                + Pct(set.Count(c => c.GuardFalls > 0), set.Count) + ", held aside off a shot " + S(Mean(set.Select(c => c.Waited(GuardWait)))) + " s" : "")
                    + " (n " + set.Count + ")");
            }
            // R958: each guard's own counts over the whole test (VaultGuards.Shots / Hits: every shot and hit since the vault woke),
            // beside what the bots recorded (GuardWatch's shots seen fired during the runs and those at a bot, OnGuardStruck's hits).
            if (guards != null)
                Log("  [info] guards: shots / hits by guard (their own counts) " + string.Join(", ", Enumerable.Range(0, R.GuardCount).Select(g =>
                        (g + 1) + " " + (R.GuardSide(g) < 0 ? "W" : "E") + " rows " + R.GuardNearRow(g) + "-" + R.GuardFarRow(g) + " " + guards.Shots(g) + " / " + guards.Hits(g)))
                    + "; the bots saw " + guardShotsSeen + " shots fired in the runs, " + all.Sum(c => c.GuardShots) + " of them at a bot, and " + all.Sum(c => c.GuardHits)
                    + " hits (" + coins.Count + " crossings met the coins)");

            // D the coin bridge and its hammers (a hit throws off the bridge: a fall back to CP2).
            var bridge = Met(all, Step.Hammer);
            Check("bridge: Jumper crossings with a fall", Share(Of(bridge, Policy.Jumper), c => c.FallsIn(R.BeatBridge) > 0), -inf, 15, " %", Of(bridge, Policy.Jumper).Count);
            Check("bridge: Run crossings with a fall", Share(Of(bridge, Policy.Run), c => c.FallsIn(R.BeatBridge) > 0), 40, inf, " %", Of(bridge, Policy.Run).Count);
            foreach (var policy in Policies)
            {
                var set = Of(bridge, policy);
                if (set.Count == 0) continue;
                Log("  [info] bridge, " + policy + ": knocked down by a hammer " + Pct(set.Count(c => c.DownsOf("hammer") > 0), set.Count)
                    + ", stopped in the rest cell " + Pct(set.Count(c => c.CellStop), set.Count) + ", hops per crossing " + S((float)set.Average(c => c.BridgeHops), "0.0")
                    + ", waits for hammer 1 " + S(Mean(set.Select(c => c.Waited("hammer1")))) + " s, hammer 2 " + S(Mean(set.Select(c => c.Waited("hammer2"))))
                    + " s, the coins' turns " + S(Mean(set.Select(c => c.Waited(CoinTurn)))) + " s; stall breaks per crossing "
                    + S((float)set.Average(c => c.BridgeBreaks), "0.00") + " (after " + S(BridgeStallBreak, "0") + " s at one place) (n " + set.Count + ")");
            }
            Log("  [info] hammers: double hits in one pass " + bridge.Sum(c => c.HammerDouble) + " (n " + bridge.Count + ")");

            // E the climb (R927's lines; R929: 7 rows x 5 files of drawers, 5.6 m).
            var face = all.Where(c => c.ClimbTries > 0).ToList();
            Check("climb: Run crossings punched", Share(Of(face, Policy.Run), c => c.Punches > 0), 25, 50, " %", Of(face, Policy.Run).Count);
            Check("climb: Jumper crossings punched", Share(Of(face, Policy.Jumper), c => c.Punches > 0), -inf, 10, " %", Of(face, Policy.Jumper).Count);
            // R929: from the Rules' plain climb for a pawn (ClimbSeconds, 5.12 s for the 5.6 m); a Sprint's lunges make its own
            // shorter. The lower end the climb with TopReach less of the face (R927's runs: the latch takes hold with the chest up
            // and the top-out starts at the lip with it, 3.57 s against the model's 3.78), the upper end 1.35 times the model (R927's
            // 5 s over 3.78 s).
            var tops = climbs.Where(c => c.Outcome == "top" && c.Piece == PieceKind.Pawn && c.Lunges <= 0).Select(c => c.Seconds).ToList();
            double plainClimb = R.ClimbSeconds(R.FaceTop - R.FaceFoot, 1);
            Check("climb: latch to standing on the roof (median, pawns' climbs without a lunge; the Rules' ClimbSeconds " + D(plainClimb, "0.00") + " s)",
                  Median(tops), Fl(R.ClimbSeconds(R.FaceTop - R.FaceFoot - TopReach, 1)), Fl(1.35 * plainClimb), " s", tops.Count);
            Check("climb: failed top-outs", face.Sum(c => c.TopoutFails), 0, 0, "", face.Count);
            foreach (var policy in Policies)
            {
                var set = Of(face, policy);
                if (set.Count == 0) continue;
                Log("  [info] climb, " + policy + ": punches per crossing " + S((float)set.Average(c => c.Punches), "0.00") + ", floored by a punch's drop "
                    + Pct(set.Count(c => c.PunchDowns > 0), set.Count) + ", stamina left at the top median " + Pct100(Median(set.Select(c => c.TopStamina)))
                    + ", climb seconds median " + S(Median(set.Select(c => c.ClimbSeconds)), "0.00") + " (n " + set.Count + ")");
            }

            // F the roof's gauntlet (a sweep or a blow ends in the pit: a fall back to CP4).
            var roof = Met(all, Step.Cell);
            Check("roof: Jumper crossings with a fall", Share(Of(roof, Policy.Jumper), c => c.FallsIn(R.BeatRoof) > 0), -inf, 20, " %", Of(roof, Policy.Jumper).Count);
            Check("roof: Run crossings with a fall", Share(Of(roof, Policy.Run), c => c.FallsIn(R.BeatRoof) > 0), 50, inf, " %", Of(roof, Policy.Run).Count);
            foreach (var policy in Policies)
            {
                var set = Of(roof, policy);
                if (set.Count == 0) continue;
                Log("  [info] roof, " + policy + ": swept by a drawer " + Pct(set.Count(c => c.DownsOf("drawer") > 0), set.Count) + ", blown off by a jet "
                    + Pct(set.Count(c => c.WindBlowOffs > 0), set.Count) + ", falls per crossing " + S((float)set.Average(c => c.FallsIn(R.BeatRoof)), "0.00")
                    + ", waits for the drawers " + S(Mean(set.Select(c => c.Waited("drawer")))) + " s, the jets " + S(Mean(set.Select(c => c.Waited("wind"))))
                    + " s, the drop " + S(Mean(Met(set, Step.Drop).Select(c => c.Waited("drop")))) + " s (n " + set.Count + ")");
            }
            if (windJets.Any(j => j != null))
                Log("  [info] roof: the jets carried " + string.Join(", ", windJets.Select((j, i) => "jet " + (i + 1) + " " + (j != null ? j.Carried.ToString() : "-")))
                    + " characters over the whole test (VaultWindJet.Carried); the bots' blow-offs " + roof.Sum(c => c.WindBlowOffs));
            if (Downs(all, "drawer") > 0)
                Log("  [info] roof: bodies a drawer's knockdown carried until up: fastest " + S(carryAcross) + " m/s across and " + S(carryUp)
                    + " m/s up, longest inside something solid " + S(carryInside, "0.00") + " s" + (carryInsideOf != null ? " (" + carryInsideOf + ")" : ""));

            // H the great scales.
            var pans = Met(all, Step.Scales);
            string crowd = probe == Probe.Scales ? " (twelve together)" : probe == Probe.Full ? " (alone)" : "";
            if (probe == Probe.ScalesJump)
                // R928: the user's "점프+슬라이딩을 통해서만": jumping without the dive, no hop may come down on the next pan.
                Check("scales, a jump alone (no dive): hops that came down on the next pan", pans.Sum(c => c.ScaleLandings), -inf, 0, "", pans.Sum(c => c.ScaleHops));
            else
            {
                Check("scales" + crowd + ": Jumper crossings with a fall", Share(Of(pans, Policy.Jumper), c => c.FallsIn(R.BeatScales) > 0), -inf, 15, " %",
                      Of(pans, Policy.Jumper).Count);
                Check("scales" + crowd + ": Run crossings with a fall", Share(Of(pans, Policy.Run), c => c.FallsIn(R.BeatScales) > 0), 20, 60, " %", Of(pans, Policy.Run).Count);
                Check("scales" + crowd + ": the longest stall at a first place (any bot)", pans.Count > 0 ? pans.Max(c => c.ScaleStall) : float.NaN, -inf, 20, " s",
                      pans.Count);
            }
            foreach (var policy in Policies)
            {
                var set = Of(pans, policy);
                if (set.Count == 0) continue;
                Log("  [info] scales, " + policy + ": hops per crossing " + S((float)set.Average(c => c.ScaleHops), "0.0") + " (dives " + S((float)set.Average(c => c.ScaleDives), "0.0")
                    + ", down on the next pan " + S((float)set.Average(c => c.ScaleLandings), "0.0") + "), falls per crossing "
                    + S((float)set.Average(c => c.FallsIn(R.BeatScales)), "0.00") + ", wait mean " + S(Mean(set.Select(c => c.Waited("scales")))) + " s, stall median "
                    + S(Median(set.Select(c => c.ScaleStall))) + " s, max " + S(set.Max(c => c.ScaleStall)) + " s, west column " + Pct(set.Count(c => c.ScaleColumn == "W"), set.Count)
                    + " (n " + set.Count + ")");
            }

            // J-L the ramp, the round door, the board (R927's lines).
            var ramp = Met(all, Step.Ramp);
            Check("ramp: Run crossings knocked down", Share(Of(ramp, Policy.Run), c => c.DownsOf("ramp") > 0), 30, 70, " %", Of(ramp, Policy.Run).Count);
            Check("ramp: Jumper crossings knocked down", Share(Of(ramp, Policy.Jumper), c => c.DownsOf("ramp") > 0), -inf, 15, " %", Of(ramp, Policy.Jumper).Count);
            var door = Met(all, Step.VaultDoor);
            Check("round door: pins", all.Sum(c => c.RoundDoorPins), 0, 0, "", door.Count);
            Check("round door: wait (mean)", Mean(door.Select(c => c.Waited("round door"))), 1.5f, 4, " s", door.Count);
            var board = Met(all, Step.Board);
            Check("board: Jumper crossings with a fall", Share(Of(board, Policy.Jumper), c => c.FallsIn(R.BeatBoard) > 0), -inf, 10, " %", Of(board, Policy.Jumper).Count);
            Check("board: Run crossings with a fall", Share(Of(board, Policy.Run), c => c.FallsIn(R.BeatBoard) > 0), 30, 60, " %", Of(board, Policy.Run).Count);
            FinaleInformation(ramp, door, board);

            if (mix)
            {
                var heavy = all.Where(c => c.Piece == PieceKind.Queen || c.Piece == PieceKind.Rook).ToList();
                Check("mix: queens and rooks stuck or pinned", heavy.Sum(c => c.Stuck + c.Pinned), 0, 0, "", heavy.Count);
                var pawns = all.Where(c => c.Piece == PieceKind.Pawn).ToList();
                float pawnDowns = Share(pawns, c => c.Downs > 0), pawnFalls = Share(pawns, c => c.Falls > 0);
                foreach (var kind in new[] { PieceKind.Queen, PieceKind.Rook, PieceKind.Knight, PieceKind.Bishop })
                {
                    var set = all.Where(c => c.Piece == kind).ToList();
                    Check("mix: " + kind + " knocked-down share - the pawns'", Share(set, c => c.Downs > 0) - pawnDowns, -inf, 10, " points", set.Count);
                    Check("mix: " + kind + " fall share - the pawns'", Share(set, c => c.Falls > 0) - pawnFalls, -inf, 10, " points", set.Count);
                }
                // The hammers throw sideways (v5 3.4), so how far one pushed a piece back along the way is information only.
                foreach (var kind in hammerBacks.GroupBy(b => b.Key))
                    Log("  [info] " + kind.Key + " pushed back by hammer knockdowns: min " + S(kind.Min(b => b.Value), "0.00") + " m, median "
                        + S(Median(kind.Select(b => b.Value)), "0.00") + " m");
                Check("mix: crossings knocked down by both hammers", all.Count(c => c.BothHammers), 0, 0, "", all.Count);
                var rookTops = climbs.Where(c => c.Outcome == "top" && c.Piece == PieceKind.Rook).Select(c => c.Seconds).ToList();
                Log("  [info] mix: rook climbs latch to roof median " + S(Median(rookTops), "0.00") + " s (n " + rookTops.Count + "; the Rules' "
                    + D(R.ClimbSeconds(R.FaceTop - R.FaceFoot, ChessPieces.Stats(PieceKind.Rook).Climb), "0.00") + " s)");
            }
        }

        // The finale by policy (information beside R927's lines): the ramp's coins, bars and jumps, the round door's shoves, the
        // board's falls, sidesteps and let-throughs (a falling body let through a closing tile), each over the crossings that met
        // the device (n), and its waits.
        static void FinaleInformation(List<Crossing> ramp, List<Crossing> door, List<Crossing> board)
        {
            foreach (var policy in Policies)
            {
                string by = ", " + policy + ": ";
                var set = Of(ramp, policy);
                if (set.Count > 0)
                    Log("  [info] ramp" + by + "knocked down by a coin " + Pct(set.Count(c => c.DownsOf("ramp") > 0), set.Count) + ", staggered by a bar "
                        + Pct(set.Count(c => c.StaggersOf("ramp") > 0), set.Count) + ", bars jumped per crossing " + S((float)set.Average(c => c.RampJumps), "0.0")
                        + " (n " + set.Count + ")");
                set = Of(door, policy);
                if (set.Count > 0)
                    Log("  [info] round door" + by + "shoved by the closing disc " + Pct(set.Count(c => c.StaggersOf("round door") > 0), set.Count) + ", wait mean "
                        + S(Mean(set.Select(c => c.Waited("round door")))) + " s (n " + set.Count + ")");
                set = Of(board, policy);
                if (set.Count > 0)
                    Log("  [info] board" + by + "crossings with a fall " + Pct(set.Count(c => c.FallsIn(R.BeatBoard) > 0), set.Count) + ", sidesteps per crossing "
                        + S((float)set.Average(c => c.BoardSidesteps), "0.0") + ", tile let-throughs " + set.Sum(c => c.TileLetThroughs) + ", wait mean "
                        + S(Mean(set.Select(c => c.Waited("board")))) + " s (n " + set.Count + ")");
            }
        }

        // R928: the Rules' careful model (CarefulRunSeconds: one careful clean run alone from the entry, its waits at the timed
        // devices; CoinsCarefulSeconds the coins alone) at the run's, the middle and the sprint's speed - the mean of
        // CarefulStarts starts CarefulSpacing s apart (R929: the Rules' own test's spread, 97 s: the coins' and the drawers'
        // hashed slots repeat on no period), whole and by beat - and beside it what the bots measured by beat (the median from a
        // beat's first entry to its last exit, waits and falls in) and whole, by policy, and its ratio to the model.
        const int CarefulStarts = 100;
        const double CarefulSpacing = .977;

        static void CarefulModel()
        {
            var speeds = new[] { R.RunSpeed, MidSpeed, R.SprintSpeed };
            var beats = new double[speeds.Length][];
            var whole = new double[speeds.Length];
            double c0 = ObstacleClock.Now;
            Log("Careful model (RoyalVaultRules.CarefulRunSeconds: one careful clean run alone from the entry, its waits at the timed devices - the scales and the rolls "
                + "cost it none, the bridge coins' carry is not in it, nor R958's coin-field guards; mean of " + CarefulStarts + " starts " + D(CarefulSpacing, "0.###") + " s apart):");
            for (int s = 0; s < speeds.Length; s++)
            {
                beats[s] = new double[R.BeatName.Length];
                var one = new double[R.BeatName.Length];
                double total = 0, lo = double.MaxValue, hi = 0, east = 0, west = 0;
                for (int k = 0; k < CarefulStarts; k++)
                {
                    double t0 = c0 + CarefulSpacing * k, seconds = R.CarefulRunSeconds(t0, speeds[s], one);
                    total += seconds;
                    lo = Math.Min(lo, seconds);
                    hi = Math.Max(hi, seconds);
                    for (int b = 0; b < one.Length; b++) beats[s][b] += one[b] / CarefulStarts;
                    east += R.CoinsCarefulSeconds(t0, speeds[s], R.SideEast) / CarefulStarts;
                    west += R.CoinsCarefulSeconds(t0, speeds[s], R.SideWest) / CarefulStarts;
                }
                whole[s] = total / CarefulStarts;
                Log("  " + D(speeds[s], "0.0") + " m/s: " + D(whole[s], "0.0") + " s (" + D(lo, "0.0") + "-" + D(hi, "0.0") + "); "
                    + string.Join(", ", Enumerable.Range(0, R.BeatName.Length).Select(b => R.BeatName[b] + " " + D(beats[s][b], "0.0")))
                    + "; the coins alone east " + D(east, "0.0") + " / west " + D(west, "0.0") + " s");
            }
            // Beside the bots (the Jumper times at the run's speed, the Sprint at the sprint's; the Run's is the run's, blind).
            Log("  measured, median seconds by beat (Run | Sprint, the model at " + D(R.SprintSpeed, "0.0") + " | Jumper, the model at " + D(R.RunSpeed, "0.0") + "):");
            for (int b = 0; b < R.BeatName.Length; b++)
            {
                var set = Visited(crossings, b);
                if (set.Count == 0) continue;
                Log("    " + BeatName(b).PadRight(11) + " " + Measured(set, Policy.Run, b) + " | " + Measured(set, Policy.Sprint, b) + " (" + D(beats[2][b], "0.0")
                    + ") | " + Measured(set, Policy.Jumper, b) + " (" + D(beats[0][b], "0.0") + ")");
            }
            if (probe == Probe.Full)
            {
                Log("    whole crossing (finishers): " + string.Join(" | ", Policies.Select(p => p + " " + S(Median(Of(crossings, p).Where(c => c.Finished).Select(c => c.Seconds)))))
                    + " (the model " + D(whole[2], "0.0") + " s at a sprint, " + D(whole[0], "0.0") + " s at a run)");
                // R929: the bots against the model at a run (R928's bots ran 1.18-1.27 times it; a person's time is guessed from that).
                float all = Median(crossings.Where(c => c.Finished).Select(c => c.Seconds));
                Log("    median of all finishers " + S(all) + " s = " + D(all / whole[0], "0.00") + " x the model at a run (R928: 1.18-1.27)");
            }
        }

        static string Measured(List<Crossing> set, Policy policy, int beat) =>
            S(Median(set.Where(c => c.Policy == policy).Select(c => Duration(At(c, beat)))));

        static void Check(string what, float value, float lo, float hi, string unit, int n)
        {
            if (n <= 0 || float.IsNaN(value)) { Log("  [n/a] " + what); return; }
            bool ok = value >= lo - 1e-4f && value <= hi + 1e-4f;
            Log("  [" + (ok ? "in" : "OUT") + "] " + what + ": " + S(value, "0.##") + unit + " (want " + Want(lo, hi, unit) + "; n " + n + ")");
        }

        static string Want(float lo, float hi, string unit)
        {
            if (lo == hi) return "= " + S(lo, "0.##") + unit;
            if (float.IsNegativeInfinity(lo)) return "<= " + S(hi, "0.##") + unit;
            if (float.IsPositiveInfinity(hi)) return ">= " + S(lo, "0.##") + unit;
            return S(lo, "0.##") + "-" + S(hi, "0.##") + unit;
        }

        static List<Crossing> Of(List<Crossing> set, Policy policy) => set.Where(c => c.Policy == policy).ToList();
        static List<Crossing> Visited(List<Crossing> set, int beat) => set.Where(c => c.Beats.ContainsKey(beat)).ToList();
        // The crossings that met a device (R927 R-F3: went through its step, waited at it, were hit by it or fell at it).
        static List<Crossing> Met(List<Crossing> set, Step device) => set.Where(c => c.Met.Contains(device)).ToList();
        static readonly BeatVisit NoVisit = new BeatVisit();
        static BeatVisit At(Crossing c, int beat) => c.Beats.TryGetValue(beat, out var sum) ? sum : NoVisit;
        static int Downs(List<Crossing> set, string device) => set.Sum(c => c.DownsBy.TryGetValue(device, out int n) ? n : 0);
        static float Duration(BeatVisit v) => float.IsNaN(v.Out) ? float.NaN : v.Out - v.In;
        static float Share(List<Crossing> set, Func<Crossing, bool> counted) => set.Count == 0 ? float.NaN : 100f * set.Count(counted) / set.Count;

        static float Median(IEnumerable<float> values)
        {
            var sorted = values.Where(v => !float.IsNaN(v)).OrderBy(v => v).ToList();
            if (sorted.Count == 0) return float.NaN;
            return sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) * .5f;
        }

        static float Mean(IEnumerable<float> values)
        {
            var list = values.Where(v => !float.IsNaN(v)).ToList();
            return list.Count == 0 ? float.NaN : list.Average();
        }

        static string Pct(int part, int whole) => whole > 0 ? (100f * part / whole).ToString("0", CultureInfo.InvariantCulture) + "%" : "-";
        static string Pct100(float share) => float.IsNaN(share) ? "-" : (100f * share).ToString("0", CultureInfo.InvariantCulture) + "%";
        static string F(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "" : v.ToString("0.###", CultureInfo.InvariantCulture);
        static string S(float v, string format = "0.0") => float.IsNaN(v) ? "-" : v.ToString(format, CultureInfo.InvariantCulture);
        static string D(double v, string format) => double.IsNaN(v) ? "-" : v.ToString(format, CultureInfo.InvariantCulture);
        static string V(Vector3 v) => "(" + S(v.x, "0.00") + ", " + S(v.y, "0.00") + ", " + S(v.z, "0.00") + ")";

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[RoyalVaultBots] " + value);
        }

        static void StopPlay(int code)
        {
            stopping = true;
            Application.logMessageReceived -= OnLog;
            if (guards != null) guards.Struck -= OnGuardStruck;
            YardKit.HitGiven -= OnHit;
            RollingSpawner.Hit -= OnRollHit;
            KillVolume.Entered -= OnFall;
            Checkpoint.Reached -= OnCheckpoint;
            EditorApplication.update -= Tick;
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            SessionState.SetInt(CodeKey, code);
            EditorApplication.isPlaying = false;
        }

        static void CompleteExit()
        {
            if (!SessionState.GetBool(ExitKey, false)) return;
            SessionState.SetBool(ExitKey, false);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
        }
    }
}
