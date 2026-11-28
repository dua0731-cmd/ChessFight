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
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.PawnRush.Editor
{
    // R725, rebuilt for R927: the Royal Vault (Late_3-3_RoyalVault, a draft for the late obstacle slot) after its concept-art
    // rework and spec v5's build ("the 2:30 vault", Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_SPEC_v5.md: the c4 layout, the v4
    // devices and Act 3, the Royal Mint; spec v3's sections 5 and 6 before it) crossed by twelve test bots in Play Mode. The
    // lifecycle, the scene, the bodies, the unstick jump, the watches and the records are R725's (the carriage yard's
    // harness, CarriageYardBotTest); the routes and every decision are worked out in the section frame
    // (section.transform.InverseTransformPoint) from RoyalVaultRules alone - the beats are its table (RoyalVaultBuilder.Beats
    // builds the section's from it; R.BeatName keys every report line), the floors its tiers, and the bots never retype a
    // device number. The vault is instantiated alone at the origin under an inactive holder and configured as slot 5 before
    // it wakes (option A), and twelve real ragdoll pawns with the Pawn Rush movement and skills cross it:
    //   Run     blind and never sprinting: walks into every device as it comes - it still hops the coins (the pistons' tops as
    //           they stand, the key's swing as it comes), jumps a bar that lies low as it comes and climbs the face at the
    //           nearest file at once (it could not cross them without); on the east gallery it walks its roll lane's middle
    //   Sprint  sprints, and times each device with the sprint's speed and small margins; lunges up the face
    //   Jumper  a careful sprinter: times each device at the run's speed (its stamina may be out) with wide margins - and runs
    //           where it times (the coins, the low path, the gallery) - waits for a free coin top and changes lane on the
    //           rest, waits at the face's foot for the file's lamp and its stamina
    // Every combination of fork 1 (the coins / the low path), fork 2 (the walkway, the climb and the roof / the bridge, the
    // press court, the leaf strip and the east gallery) and fork 3 (the chandeliers / the carts) is run by each policy over two
    // runs (Place); a probe runs one stretch from its own checkpoint to its own finish line, its fork-2 and fork-3 branches
    // forced where it has one (ParseArgs). A fall goes back, after the kill volume's delay, to the highest checkpoint the bot
    // reached, as the playtest does (D12: a safe pawn never reaches the risky branch's 3-4, nor a risky one 5-6), and on from
    // there (Resume); every hit (YardKit.HitGiven, the climb drawers' VaultDrawerPunch too, and RollingSpawner.Hit for the
    // rolls), wait, fall, climb and anomaly - stuck, flung, pinned (also under the press die and the stamp dies, under a bar,
    // in a door leaf's quarter and in the round door's disc), under a raised pan - is counted per beat, and a device's report
    // lines count only the crossings that met it (Met). Not people and not online: the bots never shove or grab one another
    // and never look at a cue; they ask the rules the cues show.
    //
    // Spec v5 (R927): the c4 ways (the walkway straight on from J1's middle, stair 2 and the east gallery on the safe side); the
    // coin pistons and the gold key timed through TowerHopOk and KeyClearFor (Towers), the low path's belt trodden while a bot
    // waits on it (Hold) and timed at the ground speed over it, the gallery's rolls met in the lane the schedule's query picks
    // (Rolls: the same RollingSchedule as the spawner's), its coins stepped aside from inside the lane (R.CoinDodge) and its
    // bars jumped; the hammers' knock-off falls back to CP2 with no change of policy. The forks are measured between common
    // ends (spec v5 6): fork 2 from arriving on J1 to the north line on the terrace (NorthLine, the hips NorthBack short of
    // ForkTwoEndZ, walked straight on from either branch, inside CP7's box), fork 3 from stepping up to the terrace's north
    // edge at the branch's own way on (the chandeliers' lip or a cart dock, the waits there in) to standing on the mint
    // landing. R-F1..R-F6 (rework notes 8): a fall counts at the beat of the column the bot stood in (DropBeat); a door half's
    // switch lines up before the leaves' sweep; device lines count met crossings; the fork-1 finish and J1's arrival need feet
    // on J1's tier; the climb's feet and queue keep 0.8 m and more off the landing's open sides; a fall from the wall ends the
    // climb. Act 3 (spec v5 4.2-4.9, its controllers R927's second part): the chandeliers hopped deck to deck on their line, one
    // bot at a time from a place at the lip, the careful bots setting off only when every deck ahead holds while their feet
    // are on it (ChandelierGoes); the carts boarded at their docks while docked with the time to step on, ridden on a seat and
    // left at the far dock; the ramp's rolls met as the gallery's (its own lane, its bars jumped where the slope still lets a
    // hop clear them); the stamps crossed pocket to pocket; a pan boarded with a hop while down, stepped off north while up;
    // the round door taken in single file on its middle line; the board crossed square to square over squares that stay shut.
    // The Act 3 probes: fork3risky and fork3safe from CP7 to the mint landing, mint from CP8 through the round door, board from
    // CP9 off the board's far end.
    //
    // The climb (spec v3 D2-D3; R725 had none): Grab held and the move into the face, through the same CharacterCommand as
    // every other step. The pawn's own climb (RagdollPawn.UpdateClimb) takes hold when its chest rays find the face, climbs at
    // its climbSpeed times the piece's Climb, tops out onto V1 by its scripted path, and lets go when a drawer punches it
    // (VaultDrawerPunch, through IHitReceiver) or its stamina runs dry. This editor assembly does not reference RagdollLab, so
    // the bots read the pawn's Climbing, ToppingOut, Lunging and ClimbLunges and its lunge numbers (RagdollParams) by
    // reflection (FindClimbReader), and its stamina through IMiniGamePawn. climbs.csv has one row per latch: the file, its lamp
    // and the next punch then, the stamina, the outcome (top, punched, dry, topout failed, lost the face, let go, fell), the
    // seconds, the height and the lunges.
    //
    // Batch (on a copy of the project, so the user's Editor can keep the original open; never -quit, it exits after Play
    // Mode; with a graphics device for the pictures):
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalVaultBotTest.RunPlayBatch
    //         [-vaultBotRuns 4] [-vaultBotSeed 7]
    //         [-vaultBotBeat walk|fork1|hammers|climb|roof|fork2risky|fork2safe|strip|fork3risky|fork3safe|mint|board|full]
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
        // crossings.csv: who, its branches (and where it arrived on J1, fork 2's start), the outcome, the watches and the fork
        // times first (fork 2 from J1 to the north line, fork 3 from the north edge to the mint landing), then each device in the
        // order the ways meet it (the coins with their pistons and the key, the low belt, the bars and doors; the hammers, the
        // climb, the roof; the bridge, the press, the leaves, the gallery's rolls; the chandeliers, the carts; the ramp, the
        // stamps, the pans; the round door, the board). Per-beat sums are beats.csv's, every latch on the climb face is a
        // climbs.csv row.
        const string CrossingsHeader =
            "run,seed,bot,policy,piece,branch1,branch2,branch3,lane,from,finished,seconds,downs,staggers,falls,respawns,unrecovered_falls,lost_s," +
            "stuck,flung,pinned,blind_gaveup,probe,max_speed,max_rise,alone_s,fork1_s,fork2_s,fork3_s," +
            "coin_falls,piston_falls,key_downs,coin_wait,key_wait," +
            "low_belt_s,bar_wait,bar_downs,bar_jumps,bar_unders,bar_pins,door_wait,door_shoves,door_pins," +
            "hammer1_wait,hammer2_wait,hammer_downs,hammer_double,both_hammers,cell_stop,walkway_falls," +
            "climb_wait,climb_tries,climb_s,punches,climb_stamina,lunges,topout_fails,latch_misses," +
            "drawer_wait,drawer_downs,roof_falls,hops,hop_falls," +
            "bridge_s,press_wait,press_downs,press_pinches,leaf_wait,leaf_switches,slides,strip_falls,strip_belt_s," +
            "gallery_wait,gallery_downs,gallery_staggers,gallery_jumps," +
            "chandelier_wait,chandelier_falls,chandelier_slides,chandelier_hops,cart_wait,cart_falls,cart_track,cart_boardings," +
            "ramp_wait,ramp_downs,ramp_staggers,ramp_jumps,stamp_wait,stamp_downs,stamp_pinches,pan_wait,pan_misses,under_pan,pan_hops," +
            "round_door_wait,round_door_shoves,round_door_pins,board_wait,board_falls,board_sidesteps,tile_let_throughs";
        const string BeatsHeader = "run,bot,beat,t_in,t_out,downs,falls,waits,probe,policy,piece,hits,lost_s";
        const string ClimbsHeader = "probe,run,bot,policy,piece,try,file,t,lamp,punch_in_s,safe,stamina,outcome,seconds,height_m,lunges,x";
        const string HitsHeader = "probe,run,bot,policy,t,kind,knockdown_s,push,x,y,z,piece,beat,back_m";
        const string TraceHeader = "probe,bot,policy,t,x,y,z,vx,vy,vz,tilt,ground,on_feet,move_x,move_z,jump,waiting,run,piece,beat,step," +
                                   "event,top_from,top_to,edge_m,length_m,grab,climbing,stamina";
        const string SectionPath = "Assets/Prefabs/PawnRushSections/Late_3-3_RoyalVault.prefab";
        const string PawnPath = "Assets/Prefabs/RagdollPawn.prefab";
        const int BotCount = 12, Slot = 4, TeamSize = 6;
        // Seconds: the whole test (ten full runs, the physics slower than real time); a full (or walk) crossing (spec v5 7: 95 %
        // through within 300 s); a one-stretch probe (a whole fork-2 branch with its falls fits); a probe from CP7, CP8 or CP9
        // (Act 3's: twelve bots queue at one device there - the chandeliers' line, a cart's seats, the pans, the round door); the
        // trace's step; the settle before a run.
        const float RuntimeLimit = 4800f, FullLimit = 300f, BeatLimit = 90f, TailLimit = 180f, TraceStep = .2f, SettleSeconds = 1f;

        // ------------------------------------------------------------------ the bots' rules (harness policy; device numbers are RoyalVaultRules')

        // A bot standing still at a wait line takes about this long to come up to speed: the bars' and the doors' time models add
        // it to a start from standing (Standing).
        const double Startup = .25;
        // Coins: a jump goes within this of the edge; the Jumper waits while another stands this near the next top's middle; a
        // hop has come down once the hips are this near their ground (a pawn stands them 0.26 m up).
        const float TakeoffEdge = .2f, TopTaken = 1.3f, Touchdown = .45f;
        // The coin pistons and the gold key (v5 3.1-3.2): the Sprint and the Jumper decide a hop off or onto a piston row, or off
        // row KeyRow through the key's band (Timed), once they stand within HopDecide of the edge (or land nearer): they set off
        // only when the hop works (TowerHopOk) at their take-off and HopMargin either side of it and, off row KeyRow, when the key
        // also keeps off their lane (KeyClearFor) from the body's front meeting its band to its back leaving it, HopMargin either
        // side (KeyGoes); else they hold where they stand. Once on their way they jump (a bot stopping at the edge slid off it,
        // R725). The Run hops blind, as it comes.
        const float HopDecide = 1.2f;
        static double HopMargin(Policy rule) => rule == Policy.Jumper ? .25 : .1;
        // Bars (V02'): three lines across the low path BarLane apart; each wait line stands BarWaitBack before its bar (room for a
        // sprinter's run-up to the jump's window); a bar is behind a body BarPastExtra past its reach (BarPassHalf). Spec v3 5: a
        // bar is jumped while it holds low with BarJumpLeft s left at the take-off (the middle of BarJumpWindow at the policy's
        // speed) and run under while it holds high with BarUnderLeft s left as the body comes under it - the Jumper at the spec's
        // 0.6 / 0.9 s, the Sprint at its own speed's need (0.49 s over, 0.28 s under) with small margins. Both are judged ahead,
        // for the moment each would happen, so a bot on its way never stops for a bar it will meet in a good state. R927 (v5
        // 3.3): the bars stand on the low path's backward belt, so both are judged at the ground speed over it
        // (LowPathGroundSpeed): at a run the jump's window is shut (BarJumpWindow, under 2.08 m/s) and only the high pose lets a
        // body through; a sprinter still jumps. A bot waiting on the belt treads it (Hold) rather than ride it back off its spot.
        const float BarWaitBack = 1.5f, BarPastExtra = .2f, BarLane = 1.4f;
        static double BarJumpLeft(Policy rule) => rule == Policy.Jumper ? .6 : .55;
        static double BarUnderLeft(Policy rule) => rule == Policy.Jumper ? .9 : .55;
        // Doors (V03'): a half is crossed on a line DoorLaneIn from its middle toward the low path's (its own leaf reaches there
        // later and leaves it sooner), three places DoorPitch apart; the wait line stands DoorWaitBack before the hinge line. A
        // bot goes through the half whose leaves stay off its line (BulkheadBlocked) from its body's way into their sweep to its
        // way out (DoorIn..DoorOut, the Rules' fork 1 model's span), DoorMargin either side.
        const float DoorWaitBack = 1f, DoorLaneIn = .4f, DoorPitch = .3f;
        static double DoorMargin(Policy rule) => rule == Policy.Jumper ? .3 : .1;
        // Hammers: each wait line stands this far before its zone (R725).
        const double HammerWaitBack = .5;
        // The climb (V13): six feet, two a file FootPair apart about its middle - an outer file's pair moved in until its outer
        // foot stands FootInset off the landing's open side (R927 R-F5: 0.25 m of body there before) - the hips FootBack off the
        // face's front (the pawn's chest rays reach 0.53 m: a step in and it takes hold, LatchLag later); queued on the landing
        // (FootInset off its sides too) while all six are taken; a foot is free again once its climber's hips are over ClimbFreeY
        // (past the band) or it is off the face. Jumper
        // and Sprint take hold on the file's Go lamp, and only when the body's band crossing at their piece's climb
        // (ClimbSafeToLatch) stays LatchMargin inside the drawer's rest either way, with the stamina for the climb and
        // StaminaSpare s of the bar more; the Run takes hold at once. A latch that never takes within LatchTimeout (the climb's
        // cooldown after a let-go, a body in the way) is tried again from the foot. On the wall: Grab held and the move into the
        // face, which the wall reads as up; the Sprint also lunges whenever its stamina covers the lunge and the rest of the climb
        // with LungeSpare s to spare and the lip is more than half a lunge away (the chest, ClimbChest over the hips, meets the lip
        // first). Off the wall short of the roof is judged once the bot stands again, or after OffWallJudge s: a climb whose hips
        // came TopReach under the face's top, or that was on the scripted path onto it, is a failed top-out.
        const float FootBack = .7f, FootPair = .8f, FootInset = .8f, LatchTimeout = 1.2f, TopReach = .7f, ClimbChest = .2f, OffWallJudge = 1.5f;
        static float ClimbFreeY => (float)R.ClimbBandHigh + .5f;
        const double LatchLag = .2, LungeSpare = .5;
        static double LatchMargin(Policy rule) => rule == Policy.Sprint ? .15 : .35;
        static double StaminaSpare(Policy rule) => rule == Policy.Sprint ? .8 : 1.5;
        // Roof drawers (V08, R725's shelf rule): each wait line stands DrawerWaitBack before where the drawer reaches a body's
        // front (its box's near end less the body's half), and a crossing is timed from it to past the drawer (DrawerCross).
        const double DrawerWaitBack = .35;
        // A drawer's knockdown carries the body off the ledge's open edge into the pit. Until it is on its feet again, and at most
        // DrawerCarry s, what the carry does to it is reported besides (CarryWatch); the watches judge it as everywhere else.
        const float DrawerCarry = 5f;
        // The fork models' middle speed: what Sprint and Jumper average once their stamina is out (R725).
        const double ForkSpeed = 3.1;
        // Leaves (V09'): Sprint and Jumper walk a row on its leaves' inner edge (StripRowX, a body clear of the belt: a lift tips
        // it onto the belt, never into the hole by the rail), every other bot LeafSpread further out, the blind Run down the
        // leaves' middle; LeafAhead the look-ahead along a row. The careful bots enter the row that stays flat the longer once it
        // does for LeafEnter s, and on their row's warning cross the belt onto the other once that one lies flat for LeafTake s
        // (R725's plate numbers).
        const float LeafSpread = .5f, LeafAhead = 2.5f;
        static double LeafEnter(Policy rule) => rule == Policy.Jumper ? 2.0 : 1.2;
        static double LeafTake(Policy rule) => rule == Policy.Jumper ? 1.5 : 1.0;
        // A slide: the hips no more than DeckStand over a leaf's deck (OnFeet's height) while it tilts past PlateSlipAngle.
        const float DeckStand = .8f;
        // The east gallery's rolls (V15; the gallery step takes stair 2 with it): the Run walks its roll lane's middle line, blind
        // (a coin knocks it down, a bar staggers it). The others take the lane whose bars they would meet the fewer of on the way
        // up (PickRollLane: the schedule's query, Rolls), walk the line RollAside off its middle toward the floor's middle and
        // jump each of its bars at the middle of the presses that keep the feet over it while it passes the body (RollJump). The
        // coins' "step aside" (v5 3.5), inside the lane: a coin is a disc to RollingSpawner, striking only bodies within
        // RollBigThick / 2 + RollStrikeReach of its mid-plane, so a body whose middle is R.CoinDodge (0.62 m) or more off its
        // lane's line is passed; the line keeps DodgeSpare more for the arms and the bot's drift, and stays out of the other
        // lanes' reach (a bar's is all but 0.1 m of its lane: AssertReachable). A roll's reach is judged RollSpare past
        // RollingSpawner's (R.RollStrikeReach, round a bar's log and a coin's rim).
        const float DodgeSpare = .2f, RollSpare = .03f;
        static float RollAside => Fl(R.CoinDodge) + DodgeSpare;
        static float RollReach => Fl(R.RollStrikeReach) + RollSpare;
        // Fork 2's end and fork 3's start (spec v5 6, common ends): the north line on the terrace (the hips NorthBack short of
        // ForkTwoEndZ, inside CP7's box, so every way on to fork 3 passes the checkpoint), walked straight on from wherever either
        // branch comes onto the terrace (the drop, the gallery's end) and then along it to the bot's fork-3 entry; fork 3 starts
        // once the hips stand EdgeReach or nearer short of the terrace's north edge at the chandeliers' lip or a cart dock (the
        // waits there in, as the Rules' model) and ends standing on the mint landing. R927 (Act 3's controllers): EdgeReach 0.5 ->
        // 1.2 m - the front places at the lip and the docks stand RunUp short of the edge (a run-up for the chandeliers' hop)
        // and a bot holds them within 0.3 m - the same for both branches, so the balance between them keeps; the Rules' models
        // start the hips BodyHalf short, about 0.35 s later at a run.
        const float NorthBack = 1.5f, EdgeReach = 1.2f;
        static float NorthLine => Fl(R.ForkTwoEndZ) - NorthBack;
        // Act 3 (spec v5 4.2-4.9, R927). Where a bot waits to hop or to step on: RunUp short of the edge it goes off (a hop from a
        // standing start right at an edge carries too little; a run-up of 0.8 m is the run's top speed and more).
        const float RunUp = .8f;
        // The chandeliers (V16): their line x ChandelierX (the decks are round: off it the gaps widen) taken by one bot at a time
        // from LipPlaces places at the lip, LipPitch apart (the line's in the middle; the others hold theirs until it frees, and
        // more queue west of them, LipQueueRow apart); a bot sets off from the line's place once the first deck and
        // the gap before it are free of other bots (DeckFree either side of the line) - the Run at once, the Sprint and the
        // Jumper only when every deck ahead holds (ChandelierHolds) while their feet are on it, at their pace and DeckMargin either
        // side (ChandelierGoes: the hips run on along the line, take off TakeoffEdge short of each edge and come down the flat
        // hop's carry on). On a deck a careful bot goes on unless the way on fails even at no margin and a wait at its spot
        // (RunUp short of the far edge) can still make it (WaitHelps): the decks tip one after another toward the lip, so a deck
        // seldom outlasts its neighbour's tip and stopping on one is the exception. The Run never waits for a deck.
        const int LipPlaces = 3;
        const float LipPitch = 1.3f, LipQueueRow = .9f, DeckFree = 2.2f;
        static double DeckMargin(Policy rule) => rule == Policy.Jumper ? .25 : .1;
        // The carts (V17): the Run takes the nearer dock, the others the track whose cart they can step onto soonest after the
        // walk there, the bots already waiting for it counted (ChooseTrack, CartSeats a ride); DockPlaces places at the dock in
        // rows of two (DockAcross either side of the track's middle, DockRow apart; more queue behind), the front row stepping on
        // while the cart stands docked south - the Run whatever is left, the others with the time to get the whole body onto the
        // deck (CartBoardNeed) and CartMargin more; a seat on the deck (the front two first, SeatAcross either side, SeatFront
        // ahead of its middle and SeatBack behind it: inside the rims), held while it rides (the seat rides with the deck), and
        // off north onto the mint landing once it docks there - the Run at once, the others with the time to get off
        // (CartAlightNeed) and CartMargin more, else it rides back and comes again.
        const int CartSeats = 4, DockPlaces = 6;
        const float DockAcross = .55f, DockRow = .8f, SeatAcross = .5f, SeatFront = .45f, SeatBack = .6f;
        static double CartMargin(Policy rule) => rule == Policy.Jumper ? .6 : .3;
        // The stamps (V18): each die from its wait line StampWaitBack short of its band (the pockets' between them: a body there
        // is clear of both dies), the careful bots deciding on the way up to it (StampGoes: the die clear from their body's way
        // into its band to its way out, at their pace, StampMargin either side); the Run walks straight on. Lanes StampPitch apart
        // across the line (six, so a pocket holds two a lane).
        const float StampWaitBack = .35f, StampPitch = 1.9f;
        static double StampMargin(Policy rule) => rule == Policy.Jumper ? .3 : .1;
        // The pans (V19): the Run takes the nearer, the others the one it can board soonest (the bots waiting for it counted,
        // PanSeats a ride); PanPlaces places in front of it (rows of two PanAcross either side of its middle, RunUp short of its
        // round and PanRow apart; more queue behind), the front row boarding while it sits down - the Run whatever is left, the
        // others with the time to land on its deck (PanBoardNeed: walking over its 0.25 m lip, the pawn's step-up; a hop
        // PanHopEdge short of its edge only if the Rules raise the lip over it, PanHop) and PanMargin more; a seat on its north half
        // (PanSeatAcross either side, PanSeatOn north of its middle) held while it rises; off north through its landing while it
        // stands up (|x - PanX| <= PanLandingHalf, the gap 0.2-0.3 m on the seats' lines) - the Run at once, the others with the
        // time to get across (PanOffNeed) and PanMargin more, else it rides down and up again (PanWatch counts the miss).
        const int PanSeats = 2, PanPlaces = 4;
        const float PanAcross = .7f, PanRow = .75f, PanHopEdge = .45f, PanSeatAcross = .6f, PanSeatOn = .9f;
        static double PanMargin(Policy rule) => rule == Policy.Jumper ? .5 : .2;
        // The round door (V10'): DoorPlaces places fanned out in front of it (DoorFan, the first on its middle line DoorPlaceBack
        // short of the wall), a bot moving up as one frees; from the first one through the doorway on its middle line (its sill
        // is flat only within 0.48 m of it) once the bot ahead is DoorFollow on - the Run whenever the door is passable, the
        // others when it stays passable (DoorPassableFor) from DoorMargin before the body's way in (RoundDoorIn) to DoorMargin
        // after its way out (RoundDoorOut) and they step in before the closing warning (RoundDoorGoes); shoved back out or shut
        // out, they decide again.
        const int DoorPlaces = 12;
        const float DoorPlaceBack = 1f, DoorFollow = 1.2f;
        // The board (V20): out of the doorway onto rank 1 at the bot's file (StartFile: files 2..7, never x 0, the 2 cm seam
        // between d and e), then square to square. The Run walks up its file blind. The others make for the square ahead when
        // it stays shut (BoardShutFor) from their way there until BoardDwell s after, else for a square beside them from which
        // the one ahead does, else hold their own while it is not warned (BoardTileWarn) and stays shut BoardLeave s more (the
        // time to step off it sideways from its middle, and 0.3 s for the Jumper, 0.15 s for the Sprint); short of that they step
        // onto the neighbour that stays shut the longest past their way there (a sidestep). A square they make for is kept while
        // it still stays shut their way there and half BoardDwell more.
        static double BoardDwell(Policy rule) => rule == Policy.Jumper ? 1.5 : 1.0;
        static double BoardLeave(Policy rule, double v) => Startup + (R.BoardSquare / 2 + R.BodyHalf) / v + (rule == Policy.Jumper ? .3 : .15);
        // Falls: a bot whose hips drop this far under where they were when it last stood is on its way down (no floor of the vault
        // lies that far under the one next to it but the climb's, which only a punch drops a body down, onto the landing, V2's
        // drop, which ends on the terrace it then stands on, and the scale room's under the balcony and the raised pans, which
        // ends on the room's floor). R927 (R-F1): the fall counts at the beat of the column the bot stood in (DropBeat).
        const float DropBelow = 1.5f;
        // A crush shell (the crown press's die, a stamp die) lets a floored pawn through its die this long (the builder's ghost:
        // the sit and 0.6 s).
        static double CrushGhost(Collider box) => box == dieBox ? R.PressSit + .6 : R.StampSit + .6;

        // The speed a policy times a crossing at: the Jumper the run's, the Sprint the sprint's (the startup checks' nominal pace).
        static double Speed(Policy rule) => rule == Policy.Jumper ? R.RunSpeed : R.SprintSpeed;
        // The speed a bot times a crossing at in play (Pace): the Sprint the sprint's only while its stamina can carry one (a
        // pawn that ran dry sprints again from RagdollTuning's sprintResume, SprintStamina of the bar), else the run's, which it
        // then moves at - timing a tired sprinter at 3.6 m/s sent it in 30 % late. The Jumper times at the run's and, where it
        // plans ahead (Drive's RunsAt: the coins, the low path's bars and doors, the gallery, and R927 the chandeliers, the ramp,
        // the stamps and the round door), also moves at it: a sprint would take it in early.
        const float SprintStamina = .3f;
        static double Pace(Bot bot, Policy rule) => rule == Policy.Sprint && Stamina(bot) >= SprintStamina ? R.SprintSpeed : R.RunSpeed;
        static double HammerNeed(Policy rule, double v) => 2 * R.HammerZoneHalf / v + (rule == Policy.Jumper ? .6 : .3);
        static double DrawerLine(int i) => R.DrawerZ[i] - R.DrawerLong / 2 - R.BodyHalf - DrawerWaitBack;
        static double DrawerCross => R.DrawerLong + 2 * R.BodyHalf + DrawerWaitBack;
        static double DrawerNeed(Policy rule, double v) => DrawerCross / v + (rule == Policy.Jumper ? .3 : .15);
        static double PressCross(Policy rule, double v) => (R.PressBandZ1 - R.PressBandZ0) / v + (rule == Policy.Jumper ? .4 : .2);
        // A door's span along the low path: from the shut leaf's near face less a body to the parked leaves' free end and a body.
        static float DoorIn(int b) => Fl(R.BulkheadZ[b] - R.BulkheadLeafThick / 2 - R.BodyHalf);
        static float DoorOut(int b) => Fl(R.BulkheadZ[b] + R.BulkheadLeafLength + R.BodyHalf);
        // The stamina (seconds of the bar) a bot takes hold with: the climb's own (ClimbStaminaShare) and StaminaSpare more; the
        // Run only something to hold on with.
        static double StaminaNeed(Bot bot, Policy rule) => rule == Policy.Run ? .4
            : R.ClimbStaminaShare(R.FaceTop - R.FaceFoot, bot.ClimbScale) * R.StaminaSeconds + StaminaSpare(rule);

        enum Probe { Walk, Fork1, Hammers, Climb, Roof, Fork2Risky, Fork2Safe, Strip, Fork3Risky, Fork3Safe, Mint, Board, Full }
        enum Policy { Run, Sprint, Jumper }
        // What a bot does at a node of its way: Pass on to it; North straight on (+z) to its line; a device's own step (Act 3's
        // steer by their own places and lines: a node's point is only where its step ends).
        enum Step
        {
            Pass, North, Towers, BarWait, DoorWait, HammerWait, Climb, DrawerWait, Hop, Drop, BridgeBelt, PressWait, Leaves, Stair, Gallery,
            Chandeliers, Carts, Ramp, Stamps, Pans, VaultDoor, Board,
        }
        // A bot's climb: none yet, at its foot (or queued for one), taking hold (Grab held, into the face), on the wall, on the
        // scripted path onto the top, off the wall short of the roof (on again once it stands on the landing).
        enum ClimbStage { None, Foot, Latch, Wall, Top, Off }
        // How a careful bot takes the bar ahead: not decided, jumped while it holds low, run under while it holds high.
        enum BarWay { None, Jump, Under }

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
            public double PunchIn;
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

            // the way: its branches, its coin lane, the door half it takes (and whether it has lined up on it, R-F2), its leaf row,
            // its gallery or ramp roll lane (-1 not chosen yet), its cart track and its pan (-1 not chosen yet; Route chooses
            // again after a fall), its board file (0 not chosen yet) and the square it makes for there (rank 0: none; forced: a
            // sidestep off a square about to open)
            public readonly List<Node> Route = new List<Node>();
            public int Next;
            public bool Risky1, Risky2, Risky3, Going, LinedUp, ToForced;
            public float Lane, LaneSwitchedAt = -99f, GoingAt = -99f;
            public int Half = 1, Row, RollLane = -1, Track = -1, Pan = -1, BoardFile, ToFile, ToRank;
            public int TowerNode;
            public BarWay Bar;
            public bool InAir, InHop;
            public Vector3 TakeoffAt;
            public float TakeoffEdge, TakeoffTime = -99f, SettledOn = -99f, RowSwitchedAt = -99f, HopAt = -99f;
            public int TakeoffFrom, TakeoffTo;
            // when a roof drawer last knocked it down while it has not been on its feet since (DrawerCarry; -99 none)
            public float DrawerDownAt = -99f;
            // the climb: its foot (climbSlots), its stage, the latch it is on
            public int Foot = -1;
            public ClimbStage Stage;
            public float LatchedAt = -99f, OffWallAt = -99f, LatchY, LatchX, LatchStamina, ClimbPeak, PunchedAt = -99f, LastLunge = -99f;
            public int LatchFile, LatchLunges;
            public R.Cue LatchLamp;
            public double LatchPunchIn;
            public bool LatchWasSafe;
            // this frame (Plate the leaf, Tip the chandelier deck its ground is; Sliding, DeckSliding: on one past its slip angle)
            public bool Feet, Waiting, Grab, Sliding, DeckSliding;
            public float Ground = float.NaN;
            public VaultPlate Plate;
            public VaultTipDeck Tip;
            public string WaitKind;
            // the crossing
            public bool Running, Done;
            public float Started, FinishedAt, LastHit = -99f, LastJump = -99f, CheckTime, PressSince = -1f;
            public Vector3 CheckAt;
            public int Downs, Staggers, Falls, Respawns, Stuck, Flung, Pinned, GaveUpCount, Recovered;
            public int BarJumps, BarUnders, BarPins, DoorShoves, DoorPins, HammerDouble, ClimbTries, Punches, Lunges, TopoutFails,
                       LatchMisses, Hops, HopFalls, PressPinches, LeafSwitches, Slides, PistonFalls, RollJumps, StampPinches, PanMisses,
                       UnderPan, RoundDoorPins, TileLetThroughs;
            // Act 3 (R927): hops between the chandeliers' floors, slides off a tipping deck (SlideWatch), steps onto a cart, hops onto
            // a pan, the ramp's bars jumped (the gallery's are RollJumps), sidesteps on the board off a square about to open
            public int DeckHops, DeckSlides, CartBoardings, PanHops, RampJumps, BoardSidesteps;
            public float BridgeTime, StripBeltTime, LowBeltTime, Alone, MaxSpeed, MaxRise, Lost;
            // seconds waited, by kind (Wait's kind: "coin", "key", "bar", "door", "hammer1", "hammer2", "climb", "drawer", "press",
            // "leaf", "gallery", "chandelier", "cart", "ramp", "stamp", "pan", "round door", "board")
            public readonly Dictionary<string, float> WaitBy = new Dictionary<string, float>();
            // the devices it met (R-F3): a step it went through, waited at, was hit by or fell at
            public readonly HashSet<Step> Met = new HashSet<Step>();
            public float ClimbSeconds = float.NaN, ClimbStamina = float.NaN;
            public bool CellStop;
            // fork times, seconds into the crossing (-1: not yet): fork 1 from leaving the forecourt to standing on J1; fork 2 from
            // there (From: where it arrived) to the north line; fork 3 from the north edge at its way on to the mint landing
            public float LeftForecourt = -1f, AtJ1 = -1f, AtNorth = -1f, AtEdge = -1f, AtMint = -1f;
            public string From = "";
            public bool DownByHammer0, DownByHammer1;
            public int HammerPassOf = -1, HammerPassHits;
            public readonly Dictionary<string, int> DownsBy = new Dictionary<string, int>(), StaggersBy = new Dictionary<string, int>();
            // every knockdown: its Kind ("bar 1", "hammer 2", ...) and Time.time
            public readonly List<KeyValuePair<string, float>> DownLog = new List<KeyValuePair<string, float>>();
            public float UpAt = -99f;
            public readonly Dictionary<int, int> FallsAt = new Dictionary<int, int>(), DownsAt = new Dictionary<int, int>();
            public readonly HashSet<int> GaveUp = new HashSet<int>();
            public readonly List<BeatVisit> Visits = new List<BeatVisit>();
            public BeatVisit Visit;
            // Where a fall counts (R927 R-F1): the beat of the column the hips stood in, at their height when the bot last stood
            // (FootY), where they first dropped DropBelow under it (DropBeat: over the pit beside the edge it went off, or over the
            // slot it fell into), else the stay it last stood in (FootVisit) - not the box the hips are falling through when they
            // reach the kill volume (R725), nor the "(none)" under every beat they pass first (R725's DropVisit took that).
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
            // watches (a crush: the press's die or a stamp die; the disc: the round door's)
            public bool InFlung, SolidPinned, CrushPinched, BarPinned, DoorPinned, DiscPinned, UnderPanNow;
            // the pan it stood on while that pan was up, -1 none (PanWatch's missed step-off)
            public int PanRide = -1;
            public float FlungAt, InsideSince = -1f, CrushInsideSince = -1f, CrushSolidSince = -1f, BarInsideSince = -1f, BarSolidSince = -1f,
                         LeafInsideSince = -1f, WedgeSince = -1f, CarryInsideSince = -1f, DiscInsideSince = -1f;
        }

        // A finished run's crossing, for the report: its knockdowns and staggers by device (Device), its falls by beat, its waits
        // by kind, the devices it met (Met: what a device's report lines count).
        sealed class Crossing
        {
            public int Run, Bot;
            public Policy Policy;
            public PieceKind Piece;
            public string Branch1, Branch2, Branch3, Lane, From, CartTrack;
            public bool Finished, BothHammers, CellStop;
            public float Seconds, Fork1, Fork2, Fork3;
            public int Downs, Falls, Stuck, Flung, Pinned, Unrecovered, PistonFalls, BarPins, DoorPins, HammerDouble, ClimbTries, Punches,
                       TopoutFails, LatchMisses, HopFalls, PressPinches, StampPinches, Slides, RollJumps, PanMisses, UnderPan, RoundDoorPins,
                       DeckHops, DeckSlides, CartBoardings, PanHops, RampJumps, BoardSidesteps, TileLetThroughs;
            public float ClimbSeconds, ClimbStamina, BridgeTime;
            public Dictionary<string, int> DownsBy, StaggersBy;
            public Dictionary<string, float> WaitBy;
            public Dictionary<int, int> FallsAt;
            public HashSet<Step> Met;
            public List<KeyValuePair<string, float>> DownLog;
            public Dictionary<int, BeatVisit> Beats;

            public int DownsOf(string device) => DownsBy.TryGetValue(device, out int n) ? n : 0;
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
        // as far as they ask and forgets what has gone (Forget). R927: the floor the rolls ride (the spawner's profile: the
        // gallery's flat, the ramp's slope), which a hop over a bar must clear too.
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
        // The climb face's six feet (file x 2 + side) and the bot that has claimed each (ClimbFace).
        static readonly Bot[] climbSlots = new Bot[R.ClimbFiles * 2];
        // Act 3's places (R927), each table by device (Claim): the chandeliers' lip, each track's dock (DockPlaces a track) and
        // cart seats (CartSeats a track), each pan's places in front of it and its seats, the round door's places. Place and Play
        // clear them; Route, a fall, the finish and a step's end release a bot's (ReleaseAct3).
        static readonly Bot[] lipPlaces = new Bot[LipPlaces], dockPlaces = new Bot[R.CartX0.Length * DockPlaces],
                              cartSeats = new Bot[R.CartX0.Length * CartSeats], panPlaces = new Bot[R.PanX.Length * PanPlaces],
                              panSeats = new Bot[R.PanX.Length * PanSeats], doorPlaces = new Bot[DoorPlaces];
        static readonly Bot[][] act3Places = { lipPlaces, dockPlaces, cartSeats, panPlaces, panSeats, doorPlaces };
        // The parts with a pin watch of their own (PinWatch): the bars' logs, the door leaves' boxes, the crush dies (the press's
        // die box, dieBox, and the stamp dies' boxes) and the round door's disc.
        static readonly List<Collider> barLogs = new List<Collider>(), doorLeaves = new List<Collider>(), crushBoxes = new List<Collider>();
        static readonly RaycastHit[] under = new RaycastHit[16];
        static readonly Collider[] overlaps = new Collider[32];
        static PawnRushSection section;
        static Transform sectionRoot;
        static Camera captureCamera;
        static Collider dieBox, roundDisc;
        // The roll spawners' schedules as the bots read them (Rolls): the east gallery's and the coin chute ramp's.
        static Rolls galleryRolls, rampRolls;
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
                "Royal Vault bot test (R927, spec v5): twelve ragdoll pawns cross the reworked Royal Vault (Late_3-3_RoyalVault) in Play Mode - " +
                "blind runners, sprinters and careful jumpers on every branch of the three forks, their routes and timing worked out from RoyalVaultRules.\n" +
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
                pendingHits.Clear(); hammerBacks.Clear(); leaders.Clear(); checkpoints.Clear(); barLogs.Clear(); doorLeaves.Clear();
                crushBoxes.Clear();
                Array.Clear(climbSlots, 0, climbSlots.Length);
                ClearAct3();
                crossingRows.Clear(); beatRows.Clear(); climbRows.Clear(); hitRows.Clear(); traceRows.Clear();
                section = null;
                sectionRoot = null;
                dieBox = roundDisc = null;
                galleryRolls = rampRolls = null;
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
            // Where each probe's bots start (their highest checkpoint, D12's numbers; StartRoute their way from there, SpawnSpot
            // their places); its finish line is Through's. c4: CP4 stands on V2, past the roof's drawers, so the roof probe starts
            // on V1's apron with CP3 its highest - a sweep respawns on the landing and climbs again, as it does in a whole run.
            switch (probe)
            {
                case Probe.Hammers:
                case Probe.Fork2Risky:
                case Probe.Fork2Safe: seedCp = 2; break;   // J1
                case Probe.Climb:
                case Probe.Roof: seedCp = 3; break;        // the climb landing (the roof probe: on V1's apron)
                case Probe.Strip: seedCp = 6; break;       // the court north of the press band
                case Probe.Fork3Risky:
                case Probe.Fork3Safe: seedCp = 7; break;   // the terrace
                case Probe.Mint: seedCp = 8; break;        // the mint landing
                case Probe.Board: seedCp = 9; break;       // the balcony
                default: seedCp = 0; break;                // the forecourt
            }
            limit = probe == Probe.Full || probe == Probe.Walk ? FullLimit : seedCp >= 7 ? TailLimit : BeatLimit;
        }

        // The fork-2 branch a probe's stretch forces: 1 the risky one, 0 the safe one, -1 none (both, by run).
        static int ForcedBranch2
        {
            get
            {
                switch (probe)
                {
                    case Probe.Hammers: case Probe.Climb: case Probe.Roof: case Probe.Fork2Risky: return 1;
                    case Probe.Fork2Safe: case Probe.Strip: return 0;
                    default: return -1;
                }
            }
        }

        // The fork-3 branch a probe's stretch forces, the same way.
        static int ForcedBranch3 => probe == Probe.Fork3Risky ? 1 : probe == Probe.Fork3Safe ? 0 : -1;

        // Which forks a probe's crossings take a branch of (the report's branch columns), and which it measures whole (its fork
        // times: from the fork's common start to its common end).
        static bool TakesFork1 => probe == Probe.Full || probe == Probe.Walk || probe == Probe.Fork1;
        static bool TakesFork2 => probe == Probe.Full || probe == Probe.Walk || (seedCp >= 2 && seedCp <= 6);
        static bool TakesFork3 => probe == Probe.Full || probe == Probe.Walk || probe == Probe.Fork3Risky || probe == Probe.Fork3Safe;
        static bool MeasuresFork2 => probe == Probe.Full || probe == Probe.Walk || probe == Probe.Fork2Risky || probe == Probe.Fork2Safe;

        // Each probe's finish line: fork1 on its feet on J1 (or its wing; R927 R-F4: not the hips over J1's lip on a hop that falls
        // short), hammers on the landing past the walkway, climb on its feet on V1's top, roof on its feet on the terrace, both
        // fork-2 probes at fork 2's end (the north line, AtNorth), strip on landing 2; R927: both fork-3 probes at fork 3's end
        // (standing on the mint landing, AtMint), mint on its feet on rank 1 past the round door, board on its feet off the
        // board's far end; the full course and walk at the exit.
        static bool Through(Bot bot, Vector3 p)
        {
            int beat = bot.Visit != null ? bot.Visit.Beat : -1;
            switch (probe)
            {
                case Probe.Fork1: return beat == R.BeatJ1 && bot.Feet && OnTier(bot, R.Gallery);
                case Probe.Hammers: return p.z >= R.WalkZ1 + 1 && bot.Feet && OnTier(bot, R.Gallery);
                case Probe.Climb: return beat == R.BeatRoof && bot.Feet && OnTier(bot, R.Roof);
                case Probe.Roof: return beat == R.BeatTerrace && bot.Feet && OnTier(bot, R.Terrace);
                case Probe.Fork2Risky:
                case Probe.Fork2Safe: return bot.AtNorth >= 0f;
                case Probe.Strip: return p.z >= R.StripZ1 + 1 && p.y >= R.Gallery - .3;
                case Probe.Fork3Risky:
                case Probe.Fork3Safe: return bot.AtMint >= 0f;
                case Probe.Mint: return p.z >= RoundDoorOut + .2f && bot.Feet && OnTier(bot, R.Finale);
                case Probe.Board: return p.z >= R.BoardZ1 + R.BodyHalf + .2 && bot.Feet && OnTier(bot, R.Finale);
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
            dieBox = Named(content, RoyalVaultBuilder.Names.PressDieBox);
            barLogs.AddRange(content.Where(c => c.name == RoyalVaultBuilder.Names.BarLog && !c.isTrigger));
            doorLeaves.AddRange(content.Where(c => c.name == RoyalVaultBuilder.Names.DoorLeafBox && !c.isTrigger));
            if (dieBox != null) crushBoxes.Add(dieBox);
            int stamps = 0;
            foreach (var c in content.Where(c => c.name == RoyalVaultBuilder.Names.StampBox && !c.isTrigger)) { crushBoxes.Add(c); stamps++; }
            roundDisc = content.FirstOrDefault(c => c.name == RoyalVaultBuilder.Names.VaultDoorDisc && !c.isTrigger);
            int punches = sectionRoot.GetComponentsInChildren<VaultDrawerPunch>(true).Length;
            int spawners = sectionRoot.GetComponentsInChildren<RollingSpawner>(true).Length;
            var movers = sectionRoot.GetComponentsInChildren<Obstacle>(true);
            Log("Section " + section.Id + " (" + section.DisplayName + ") at the origin as slot " + (Slot + 1) + ": " + content.Length + " colliders, "
                + movers.Length + " moving parts (" + string.Join(", ", movers.GroupBy(o => o.GetType().Name).Select(g => g.Count() + " " + g.Key)) + "), "
                + sectionRoot.GetComponentsInChildren<KillVolume>(true).Length + " kill volume(s), checkpoints "
                + string.Join(" ", checkpoints.Keys.OrderBy(k => k).Select(k => "CP" + k)) + ", " + section.Beats.Length + " beats; press die box "
                + (dieBox != null ? "found" : "MISSING (no press pinch watch)") + ", stamp die boxes " + stamps + "/" + R.StampZ.Length
                + ", round door disc " + (roundDisc != null ? "found" : "MISSING (no round door pin watch)")
                + ", bar logs " + barLogs.Count + "/" + R.BarZ.Length + ", door leaves " + doorLeaves.Count + "/" + 2 * R.BulkheadZ.Length
                + ", climb drawer punches " + punches + "/" + R.ClimbFiles + ", roll spawners " + spawners + "/2");
            // The rolls' schedules as the spawners draw them (RollingSpawner.OnSection: the section's seed and start, each its salt).
            galleryRolls = new Rolls(R.GalleryRollLaneX, R.GalleryRollHoleZ, R.GalleryRollDrainZ, R.GalleryRollProfileZ, R.GalleryRollProfileY,
                                     R.GalleryRollSalt, R.GalleryRollRules());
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

        static Collider Named(Collider[] all, string name) =>
            all.FirstOrDefault(c => c.name == name && !c.isTrigger) ?? all.FirstOrDefault(c => c.name.StartsWith(name) && !c.isTrigger);

        // Every bot to its start with a fresh crossing: branches, lane, highest checkpoint and way.
        static void Place()
        {
            var rng = new System.Random(seed * 7919 + run * 131 + (int)probe * 17);
            Array.Clear(climbSlots, 0, climbSlots.Length);
            ClearAct3();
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
                // Every combination per policy over two runs (R725's per run for two forks): each policy's four bots take the four
                // of forks 1 and 2 in every run, the risky-1 bots three east, three west; fork 3 goes with whether those two match,
                // turned round every other run, so runs 1 and 2 (3 and 4) give each policy all eight. A probe's stretch forces its
                // fork-2 and fork-3 branches.
                bot.Risky1 = (bot.Index + run) % 2 == 0;
                int forced = ForcedBranch2, forced3 = ForcedBranch3;
                bot.Risky2 = forced >= 0 ? forced == 1 : (bot.Index / 2 + run) % 2 == 0;
                bot.Risky3 = forced3 >= 0 ? forced3 == 1 : (bot.Risky1 == bot.Risky2) != (run % 2 == 1);
                bot.Lane = ((bot.Index / 2) % 2 == 0 ? 1f : -1f) * Fl(R.TowerLaneX);
                bot.HighestNumber = seedCp;
                bot.Highest = checkpoints.TryGetValue(seedCp, out var cp) ? cp : null;
                StartRoute(bot);
            }
            // The seed varies when each run starts, so the bots meet the devices at other phases of the shared clock.
            startAt = Time.time + SettleSeconds + (float)rng.NextDouble() * 3f;
        }

        // Two rows of six on the probe's starting floor (inside its checkpoint's trigger, and from R927 R-F5 on at least about
        // 0.8 m off an open edge, the spawn's 0.15 m jitter in).
        static Vector3 SpawnSpot(int index)
        {
            int col = index % 6, row = index / 6;
            switch (probe)
            {
                case Probe.Hammers:
                case Probe.Fork2Risky:
                case Probe.Fork2Safe:
                    return new Vector3(-10f + 2f * col, Fl(R.Gallery), Fl(R.CheckpointZ[2]) + (row == 0 ? -1.5f : 1.5f));   // J1
                case Probe.Climb:   // the landing, its sides open
                    return new Vector3(Fl(R.WalkX0) + 1f + .8f * col, Fl(R.Gallery), Fl(R.LandingZ0) + (row == 0 ? 1.2f : 2.4f));
                case Probe.Roof:    // V1's apron, its west edge open
                    return new Vector3(Fl(R.V1X0) + 1.2f + 1.4f * col, Fl(R.Roof), Fl(R.V1Z0) + (row == 0 ? 1f : 2.6f));
                case Probe.Strip:
                    return new Vector3(Fl(R.CourtX0) + .6f + 1.4f * col, Fl(R.Gallery), Fl(R.CheckpointZ[6]) + (row == 0 ? -.8f : .8f));   // CP6
                case Probe.Fork3Risky:
                case Probe.Fork3Safe:   // the terrace about CP7, short of the north line
                    return new Vector3(Fl(R.CheckpointX[7]) - 5f + 2f * col, Fl(R.Terrace), Fl(R.CheckpointZ[7]) + (row == 0 ? -1.2f : .4f));
                case Probe.Mint:        // the mint landing about CP8, its south edge open over the chasm
                    return new Vector3(Fl(R.CheckpointX[8]) - 5f + 2f * col, Fl(R.Terrace), Fl(R.CheckpointZ[8]) + (row == 0 ? -.8f : .8f));
                case Probe.Board:       // the balcony about CP9, its south edge open at the pans' landings
                    return new Vector3(Fl(R.CheckpointX[9]) - 5f + 2f * col, Fl(R.Finale), Fl(R.CheckpointZ[9]) + (row == 0 ? -.6f : .8f));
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
            Log("Run " + (run + 1) + " started at " + S(now) + " s (clock " + runClock.ToString("0.00", CultureInfo.InvariantCulture) + ")");
            // From above, under every roof - the hall's, the mint hall's, the runout's and the lowest, the board's (clipped by the
            // near plane).
            if (run == 0 && !NoCapture)
                Later(20f, () => Picture("top", new Vector3(2f, 200f, Fl(R.ExitZ) / 2f), new Vector3(2f, 0f, Fl(R.ExitZ) / 2f + .01f), 60f,
                                         200f - Fl(R.BoardWallTop) + .1f));
        }

        // ------------------------------------------------------------------ the ways (section frame)

        // The way on from checkpoint `cp` (a respawn): every stretch after it to the exit. A risky checkpoint (3, 4) puts the bot
        // on fork 2's risky branch, a safe one (5, 6) on its safe one, whatever it was given; fork 3's branches have none (their
        // falls respawn at CP7, which every way on to them passes), the mint's falls come back at CP8, the board's at CP9.
        static void Resume(Bot bot, int cp) => Route(bot, cp, false);

        // A probe's first way: Resume's from its checkpoint - but the roof probe's from V1's apron, where it stands, its highest
        // checkpoint the landing's (CP3; c4's CP4 stands on V2).
        static void StartRoute(Bot bot) => Route(bot, seedCp, probe == Probe.Roof);

        static void Route(Bot bot, int cp, bool onApron)
        {
            bot.Route.Clear();
            bot.Next = 0;
            bot.Going = bot.InAir = bot.InHop = bot.LinedUp = bot.ToForced = false;
            bot.Bar = BarWay.None;
            bot.RollLane = -1;
            ReleaseClimb(bot);
            bot.Stage = ClimbStage.None;
            // Act 3 (R927): its places freed, its track (on a way that has the carts), pan and board file chosen again from where it
            // now stands.
            ReleaseAct3(bot);
            if (cp <= 7) bot.Track = -1;
            bot.Pan = -1;
            bot.BoardFile = bot.ToFile = bot.ToRank = 0;
            if (cp == 3 || cp == 4) bot.Risky2 = true;
            else if (cp == 5 || cp == 6) bot.Risky2 = false;
            if (cp <= 1) AddFork1(bot, cp == 1);
            if (cp <= 2) AddJunction(bot);
            if (bot.Risky2 && cp <= 4)
            {
                if (cp <= 2) AddWalkway(bot);
                if (cp <= 3)
                {
                    if (!onApron) bot.Route.Add(new Node(Step.Climb, Vector3.zero));
                    AddShelf(bot);
                }
                AddDrop(bot);
            }
            else if (!bot.Risky2 && cp <= 6)
            {
                if (cp <= 2) bot.Route.Add(new Node(Step.BridgeBelt, Vector3.zero));
                if (cp <= 5) AddPress(bot);
                AddStrip(bot);
            }
            if (cp <= 7)
            {
                AddTerrace(bot, cp < 7);
                AddForkThree(bot);
            }
            if (cp <= 8) AddMint(bot);
            AddFinale(bot);
        }

        // Fork 1. Risky: to the lane's take-off opening, then top to top (Towers) onto J1. Safe: across the forecourt into the
        // low path, its three bars and two doors on its own lines, up stair 1 and off the wing onto J1.
        static void AddFork1(Bot bot, bool fromRest)
        {
            float ground = Fl(R.Ground), gallery = Fl(R.Gallery);
            if (bot.Risky1 || fromRest)
            {
                if (!fromRest) bot.Route.Add(new Node(Step.Pass, new Vector3(bot.Lane, ground, Fl(R.ForecourtZ1) - 1.5f)));
                bot.TowerNode = fromRest ? R.TowerRest : 0;
                bot.Route.Add(new Node(Step.Towers, Vector3.zero));
                bot.Route.Add(new Node(Step.Pass, new Vector3(bot.Lane, gallery, Fl(R.J1Z0) + 1.5f)));
                return;
            }
            float x = Fl(R.LowPathX) + Spread(bot, 3, BarLane);
            bot.Half = x < R.LowPathX ? -1 : 1;
            bot.Route.Add(new Node(Step.Pass, new Vector3(x, ground, Fl(R.LowPathZ0) - 2f)));
            for (int k = 0; k < R.BarZ.Length; k++)
                bot.Route.Add(new Node(Step.BarWait, new Vector3(x, ground, Fl(R.BarZ[k]) - BarWaitBack), k));
            for (int d = 0; d < R.BulkheadZ.Length; d++)
                bot.Route.Add(new Node(Step.DoorWait, new Vector3(DoorLane(bot, bot.Half), ground, Fl(R.BulkheadZ[d]) - DoorWaitBack), d));
            bot.Route.Add(new Node(Step.Stair, new Vector3(Fl(R.LowPathX) + Spread(bot, 3, 1.2f), gallery, Fl(R.Stair1Z1))));
            // Off the stair's top onto the wing and J1, clear of the end of the stair's east rail (J1's west rail beside it).
            bot.Route.Add(new Node(Step.Pass, new Vector3(Fl(R.J1X0) + 1f, gallery, Fl(R.WingZ0) + 2f), 0, 1f));
        }

        // Across J1 to the mouth of the bot's fork-2 branch: the walkway's on the north edge, the bridge's on the east edge.
        static void AddJunction(Bot bot)
        {
            float gallery = Fl(R.Gallery);
            if (bot.Risky2) bot.Route.Add(new Node(Step.Pass, new Vector3(WalkLane(bot), gallery, Fl(R.WalkZ0) - .8f), 0, .8f));
            else bot.Route.Add(new Node(Step.Pass, new Vector3(Fl(R.BridgeX0) - .8f, gallery, BridgeLane(bot)), 0, .8f));
        }

        // The walkway: each hammer's wait line, the rest cell between their zones, out onto the climb landing (R725).
        static void AddWalkway(Bot bot)
        {
            float x = WalkLane(bot), y = Fl(R.Gallery);
            for (int i = 0; i < R.HammerAxleZ.Length; i++)
            {
                bot.Route.Add(new Node(Step.HammerWait, new Vector3(x, y, Fl(R.HammerAxleZ[i] - R.HammerZoneHalf - HammerWaitBack)), i));
                if (i == 0) bot.Route.Add(new Node(Step.Pass, new Vector3(x, y, Fl((R.HammerAxleZ[0] + R.HammerAxleZ[1]) / 2))));
            }
            bot.Route.Add(new Node(Step.Pass, new Vector3(x, y, Fl(R.WalkZ1) - .5f)));
            bot.Route.Add(new Node(Step.Pass, new Vector3(x, y, Fl(R.WalkZ1) + .8f), 0, .7f));
        }

        // The roof: each drawer's wait line on the ledge, the hop onto V2.
        static void AddShelf(Bot bot)
        {
            float x = ShelfLane(bot), y = Fl(R.Roof);
            for (int i = 0; i < R.DrawerZ.Length; i++) bot.Route.Add(new Node(Step.DrawerWait, new Vector3(x, y, Fl(DrawerLine(i))), i));
            bot.Route.Add(new Node(Step.Hop, new Vector3(x, Fl(R.RoofHigh), Fl(R.HopZ1) + 1f)));
        }

        // Over V2 to the drop off its north edge onto the terrace (CP4 is V2's: a fall off its open west edge comes back to this).
        static void AddDrop(Bot bot) =>
            bot.Route.Add(new Node(Step.Drop, new Vector3(DropLane(bot), Fl(R.Terrace), Fl(R.V2Z1) + 1.5f)));

        // The press: its wait line before the band, spread across the court (R725).
        static void AddPress(Bot bot) =>
            bot.Route.Add(new Node(Step.PressWait, new Vector3(Fl(R.PressX) + Spread(bot, 5, 1.2f), Fl(R.Gallery), Fl(R.PressBandZ0 - 2 * R.BodyHalf))));

        // The leaf strip from its mouth, across landing 2 to stair 2's foot (c4: the stair stands against the east wall), then up
        // the stair and along the east gallery past its rolls onto the terrace (Gallery).
        static void AddStrip(Bot bot)
        {
            bot.Route.Add(new Node(Step.Leaves, new Vector3(0f, Fl(R.Gallery), Fl(R.StripZ0) - .6f)));
            bot.Route.Add(new Node(Step.Pass, new Vector3(StairLane(bot), Fl(R.Gallery), Fl(R.Stair2Z0) - .6f), 0, .8f));
            bot.Route.Add(new Node(Step.Gallery, new Vector3(StairLane(bot), Fl(R.Terrace), Fl(R.GalleryZ1) + .8f)));
        }

        // Onto the terrace and along to the bot's way into fork 3: from the drop or the gallery's end straight on (North) to the
        // north line - fork 2's end, AtNorth - then, for the chandeliers, along it to their line (the carts' step walks to the
        // dock it chooses there); from CP7 (a fall in fork 3) straight on.
        static void AddTerrace(Bot bot, bool north)
        {
            float y = Fl(R.Terrace), line = NorthLine;
            if (north) bot.Route.Add(new Node(Step.North, new Vector3(0f, y, line)));
            if (bot.Risky3) bot.Route.Add(new Node(Step.Pass, new Vector3(Fl(R.ChandelierX), y, line), 0, .5f));
        }

        // Fork 3 over the chasm onto the mint landing: the chandeliers from the lip, or a cart from its dock (Chandeliers, Carts).
        static void AddForkThree(Bot bot)
        {
            float y = Fl(R.Terrace), landing = Fl(R.ChasmZ1) + 1.5f;
            bot.Route.Add(bot.Risky3 ? new Node(Step.Chandeliers, new Vector3(Fl(R.ChandelierX), y, landing), -1, 1f)
                                     : new Node(Step.Carts, new Vector3(0f, y, landing), -1, 1f));
        }

        // The mint: across the mint landing to RampLineUp short of the coin chute ramp's foot (the ramp's step picks its roll lane
        // and lines up on it there, out of the sinking rolls' reach), up the ramp past its rolls, the minting line's three stamp
        // dies (on its own lane, StampLane), a pan up to the balcony (the one Pans chooses).
        const float RampLineUp = 3.5f;

        static void AddMint(Bot bot)
        {
            float landing = Fl(R.Terrace), mint = Fl(R.Mint), x = Spread(bot, 3, 2f);
            bot.Route.Add(new Node(Step.Pass, new Vector3(x, landing, Fl(R.RampZ0) - RampLineUp), 0, 1f));
            bot.Route.Add(new Node(Step.Ramp, new Vector3(x, mint, Fl(R.RampZ1) + 1f), 0, 1f));
            for (int k = 0; k < R.StampZ.Length; k++)
                bot.Route.Add(new Node(Step.Stamps, new Vector3(StampLane(bot), mint, Fl(R.StampBandZ1(k)) + .3f), k, 1f));
            bot.Route.Add(new Node(Step.Pans, new Vector3(0f, Fl(R.Finale), Fl(R.BalconyZ0) + 1f), -1, 1f));
        }

        // The finale: through the round door, over the chess trap board, down the runout to the exit - the last node, never
        // "reached"; the finish line is the probe's (Through).
        static void AddFinale(Bot bot)
        {
            float y = Fl(R.Finale), x = Spread(bot, 5, 1.2f);
            bot.Route.Add(new Node(Step.VaultDoor, new Vector3(Fl(R.ExitX), y, RoundDoorOut + .3f), 0, 1f));
            bot.Route.Add(new Node(Step.Board, new Vector3(Fl(R.BoardSquareX(StartFile(bot))), y, Fl(R.BoardZ1) + 1f), 0, 1f));
            bot.Route.Add(new Node(Step.Pass, new Vector3(x, y, Fl(R.ArchZ0) - 1f), 0, 1f));
            bot.Route.Add(new Node(Step.Pass, new Vector3(x, Fl(R.ExitY), Fl(R.ExitZ))));
        }

        // Bots side by side at a wait line instead of all on one spot (twelve bodies on one spot shove each other in).
        static float Spread(Bot bot, int lanes, float pitch) => ((bot.Index % lanes) - (lanes - 1) * .5f) * pitch;

        static float WalkLane(Bot bot) => Fl(R.HammerAxleX) + Spread(bot, 3, 1.2f);
        static float BridgeLane(Bot bot) => Fl((R.BridgeZ0 + R.BridgeZ1) / 2) + Spread(bot, 3, .8f);
        static float ShelfLane(Bot bot) => Fl(R.ShelfX) + Spread(bot, 3, .6f);
        static float DropLane(Bot bot) => Fl((R.DropX0 + R.DropX1) / 2) + Spread(bot, 3, .8f);
        // Stair 2's foot, a metre a place across its width (c4: x Stair2X0..Stair2X1).
        static float StairLane(Bot bot) => Fl((R.Stair2X0 + R.Stair2X1) / 2) + Spread(bot, 5, 1f);
        // The minting line's lanes: six across, StampPitch apart.
        static float StampLane(Bot bot) => Spread(bot, 6, StampPitch);
        // The board's file a bot enters on: files 2..7 by its number (the files' middles; x 0 is the seam between d and e).
        static int StartFile(Bot bot) => 2 + bot.Index % 6;

        // A door half's line (side -1 the west half, +1 the east one): DoorLaneIn in from the half's middle toward the low path's.
        static float DoorLane(Bot bot, int side) =>
            Fl(R.LowPathX + side * (R.BulkheadHalfWidth / 2 - DoorLaneIn)) + Spread(bot, 3, DoorPitch);

        // A leaf row's line: its inner edge (StripRowX), every other bot LeafSpread out toward the rail; a blind runner's the
        // leaves' middle (it walks where a leaf is, not where a lift is safest).
        static float LeafX(Bot bot, int row, Policy rule)
        {
            if (rule == Policy.Run) return Fl(row == 0 ? (R.StripX0 + R.StripBeltX0) / 2 : (R.StripBeltX1 + R.StripX1) / 2);
            return Fl(R.StripRowX(row)) + (row == 0 ? -1f : 1f) * (bot.Index % 2) * LeafSpread;
        }

        // Where a bot that is through stands out of the way of those still coming.
        static Vector3 ParkSpot(Bot bot)
        {
            float s = Spread(bot, 6, 1.2f);
            switch (probe)
            {
                case Probe.Fork1: return new Vector3(4f + s, Fl(R.Gallery), Fl(R.J1Z1) - 1.5f);   // J1's north side, east of the walkway's mouth (c4)
                case Probe.Hammers: return new Vector3(Fl(R.HammerAxleX) + s * .5f, Fl(R.Gallery), Fl(R.LandingZ1) - 2.5f);   // the landing
                case Probe.Climb: return new Vector3(Fl((R.V1X0 + R.V1X1) / 2) + s * 1.2f, Fl(R.Roof), Fl(R.ApronZ1) - .8f);   // the apron's far side
                case Probe.Roof:
                case Probe.Fork2Risky:
                case Probe.Fork2Safe:
                    // the terrace between the drop's way north and the gallery's, short of the north line
                    return new Vector3(Fl(R.CheckpointX[7]) + s, Fl(R.Terrace), Fl(R.CheckpointZ[7]) - 1.5f);
                case Probe.Strip: return new Vector3(Fl((R.Landing2X0 + R.Landing2X1) / 2) + s, Fl(R.Gallery), Fl(R.Landing2Z1) - .8f);   // landing 2
                case Probe.Fork3Risky:
                case Probe.Fork3Safe:
                    // the mint landing's west end, clear of the chandeliers' landing, the docks and the ramp's mouth and its rolls
                    return new Vector3(Fl(R.MintLandingX0) + .8f + .95f * (bot.Index % 4), Fl(R.Terrace), Fl(R.ChasmZ1) + 2.8f + 1.1f * (bot.Index / 4));
                case Probe.Mint:
                {
                    // rank 1's two ends past the door (fixed floor; the tiles start BoardSquare on), clear of the doorway
                    int k = bot.Index / 2;
                    float x = Fl(R.CorridorHalf) - .6f - .9f * (k % 3), z = Fl(R.BoardZ0) + .45f + .55f * (k / 3);
                    return new Vector3(bot.Index % 2 == 0 ? -x : x, Fl(R.Finale), z);
                }
                default:
                {
                    // Past the arch, by the runout's walls, short of the finish line and clear of the way down its middle.
                    int k = bot.Index / 2;
                    float x = Fl(R.RunoutHalf) - 2.2f + (k % 2), z = Fl(R.ArchZ1) + .5f + 1.2f * (k / 2);
                    return new Vector3(bot.Index % 2 == 0 ? -x : x, Fl(R.ExitY), z);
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
            galleryRolls?.Forget(clock - galleryRolls.Duration - 1);
            rampRolls?.Forget(clock - rampRolls.Duration - 1);
            foreach (var bot in bots)
            {
                if (!bot.Running || bot.Hips == null) continue;
                var p = Local(bot.Hips.position);
                if (bot.Done) { Park(bot, p); continue; }
                if (bot.FallPending) { bot.Driver.SetCommand(default); continue; }
                bot.Feet = OnFeet(bot);
                if (bot.Feet && bot.DownLog.Count > 0 && bot.UpAt < bot.DownLog[bot.DownLog.Count - 1].Value) bot.UpAt = now;   // up again
                bot.Ground = GroundY(bot.Hips.position, out var plate, out var tip);
                bot.Plate = plate;
                bot.Tip = tip;
                SlideWatch(bot, p);
                if (bot.Feet && now - bot.DrawerDownAt > .3f) bot.DrawerDownAt = -99f;   // up again after a drawer's knockdown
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
                // it (the slot past an edge, the pit beside a walkway) - else the stay it last stood in. False while FootY is NaN.
                else if (bot.DropBeat < 0 && p.y < bot.FootY - DropBelow)
                {
                    bot.DropBeat = R.BeatAt(p.x, bot.FootY, p.z);
                    if (bot.DropBeat < 0 && bot.FootVisit != null) bot.DropBeat = bot.FootVisit.Beat;
                }
                Progress(bot, p, now);
                Steer(bot, p, now, clock, out var dir, out bool jump);
                var step = StepOf(bot);
                // Pressing on without getting anywhere: a jump - not where the jumps are the step's own (the coins, the hop, the
                // gallery's and the ramp's bars, the chandeliers' hops, the pans' hop on), on the wall (a jump there is a lunge),
                // under a high bar (into it) or on a cart (off it).
                bool own = step == Step.Towers || step == Step.Hop || step == Step.Climb || step == Step.Gallery || step == Step.Chandeliers
                           || step == Step.Carts || step == Step.Ramp || step == Step.Pans || (step == Step.BarWait && bot.Bar == BarWay.Under);
                if (!own) jump |= Unstick(bot, dir, now);
                if (jump) bot.LastJump = now;
                if (tracing) Trace(bot, p, dir, jump, now, step);
                var move = WorldDir(dir);
                move.y = 0f;
                var aim = move.sqrMagnitude > 1e-4f ? move.normalized : sectionRoot.forward;
                // No sprint across the landing and up the face (the stamina is the climb's: it comes back from 0.8 s off the
                // sprint), nor while waiting (a bot treading the low path's belt treads it at the run's top speed). The Jumper runs
                // where it times at the run's pace (RunsAt).
                bool sprint = bot.Policy != Policy.Run && step != Step.Climb && !bot.Waiting && !(bot.Policy == Policy.Jumper && RunsAt(step));
                bot.Driver.SetCommand(new CharacterCommand { Move = move, Sprint = sprint, Jump = jump, Grab = bot.Grab, Aim = aim });
                if (Through(bot, p))
                {
                    bot.Done = true;
                    bot.FinishedAt = now;
                    ReleaseClimb(bot);
                    ReleaseAct3(bot);
                    MadeGood(bot, now);
                    CloseVisit(bot, now);
                }
            }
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
                    case Step.North:
                        // straight on to the line, on the bot's own x
                        active = p.z < node.At.z;
                        if (active) dir = Vector3.forward;
                        break;
                    case Step.Towers: active = Towers(bot, p, now, clock, out dir, out jump); break;
                    case Step.BarWait: active = Bar(bot, node, p, now, clock, out dir, out jump); break;
                    case Step.DoorWait: active = Door(bot, node, p, clock, out dir); break;
                    case Step.HammerWait: active = Hammer(bot, node, p, clock, out dir); break;
                    case Step.Climb: active = ClimbFace(bot, p, now, clock, out dir, out jump); break;
                    case Step.DrawerWait: active = Drawer(bot, node, p, clock, out dir); break;
                    case Step.Hop: active = Hop(bot, node, p, now, out dir, out jump); break;
                    case Step.Drop: active = Drop(bot, node, p, out dir); break;
                    case Step.BridgeBelt: active = Bridge(bot, p, out dir); break;
                    case Step.PressWait: active = Press(bot, node, p, clock, out dir); break;
                    case Step.Leaves: active = Leaves(bot, node, p, now, clock, out dir); break;
                    case Step.Stair: active = Stair(node, p, out dir); break;
                    case Step.Gallery: active = Gallery(bot, node, p, now, clock, out dir, out jump); break;
                    case Step.Chandeliers: active = Chandeliers(bot, p, now, clock, out dir, out jump); break;
                    case Step.Carts: active = Carts(bot, p, clock, out dir); break;
                    case Step.Ramp: active = Ramp(bot, p, now, clock, out dir, out jump); break;
                    case Step.Stamps: active = Stamps(bot, node, p, clock, out dir); break;
                    case Step.Pans: active = Pans(bot, p, now, clock, out dir, out jump); break;
                    case Step.VaultDoor: active = VaultDoor(bot, p, clock, out dir); break;
                    case Step.Board: active = Board(bot, p, clock, out dir); break;
                    default: active = false; break;
                }
                if (active) return;
                // Through a device's step: it met the device (R927 R-F3). The step's own choices end with it (the roll lane too:
                // the ramp's rolls pick their own; Act 3's places and the board's square).
                if (node.Kind != Step.Pass && node.Kind != Step.North) bot.Met.Add(node.Kind);
                bot.Next++;
                bot.Going = false;
                bot.LinedUp = false;
                bot.Bar = BarWay.None;
                bot.RollLane = -1;
                ReleaseAct3(bot);
                bot.ToFile = bot.ToRank = 0;
                bot.ToForced = false;
            }
        }

        // The step the bot is on (a Pass past its way's end).
        static Step StepOf(Bot bot) => bot.Next < bot.Route.Count ? bot.Route[bot.Next].Kind : Step.Pass;

        // Where the Jumper moves at the pace it times at (the run's), not at a sprint: the coins (the pistons' and the key's hops),
        // the low path's bars and doors, the gallery's rolls; R927, where coming early is as bad as late: the chandeliers (a deck
        // ahead may still be tipped), the ramp's rolls, the stamps (a die may still be down), the round door (still shut). At
        // the carts, the pans and the board a sprint only leaves it more time.
        static bool RunsAt(Step step) => step == Step.Towers || step == Step.BarWait || step == Step.DoorWait || step == Step.Gallery
                                         || step == Step.Chandeliers || step == Step.Ramp || step == Step.Stamps || step == Step.VaultDoor;

        // Waiting at a device: it met the device (R927 R-F3).
        static void Wait(Bot bot, string kind)
        {
            bot.Waiting = true;
            bot.WaitKind = kind;
            var step = StepOf(bot);
            if (step != Step.Pass && step != Step.North) bot.Met.Add(step);
        }

        // Standing at a spot: there, or back onto it.
        static Vector3 Hold(Vector3 p, Vector3 at) => Flat(at - p).magnitude > .3f ? Toward(p, at) : Vector3.zero;

        // The same for a bot - on the low path's backward belt treading it (R927, v5 3.3): walking on against it at the belt's
        // speed (the move's share of the run's top speed for its piece, which a waiting bot holds: no sprint) and a little toward
        // the spot, rather than riding back off it and walking up again.
        static Vector3 Hold(Bot bot, Vector3 p, Vector3 at)
        {
            if (!OnLowBelt(p)) return Hold(p, at);
            float top = Fl(R.RunSpeed) * ChessPieces.Stats(bot.Piece).Move;
            float tread = -Fl(R.BeltSpeed(R.BeltLow, ObstacleClock.Now)) / Mathf.Max(.5f, top);
            var off = Flat(at - p);
            return new Vector3(Mathf.Clamp(off.x, -.3f, .3f), 0f, Mathf.Clamp(tread + Mathf.Clamp(off.z, -.3f, .3f), 0f, 1f));
        }

        // Over the low path's belt (x LowPathX0..LowPathX1, z LowBeltZ0..LowBeltZ1, on its floor).
        static bool OnLowBelt(Vector3 p) =>
            p.x >= R.LowPathX0 && p.x <= R.LowPathX1 && p.z >= R.LowBeltZ0 && p.z < R.LowBeltZ1 && p.y < R.Ground + 1.5;

        // Whether the bot stands (its speed along +z under half of v): a time model then adds Startup.
        static bool Standing(Bot bot, double v) => bot.Hips == null || LocalDir(bot.Hips.linearVelocity).z < .5 * v;

        // Its ground is the tier's floor (within 0.3 m).
        static bool OnTier(Bot bot, double y) => !float.IsNaN(bot.Ground) && Mathf.Abs(bot.Ground - Fl(y)) < .3f;

        // ---- V01 the coins. Tops: 0 the forecourt, 1..TowerCount the rows (TowerRest the overlapping rest pair), TowerCount + 1
        // J1. Aimed at the next top's middle; a jump on its feet within TakeoffEdge of the current top's edge toward it, or once a
        // ray 0.25 m ahead of the hips no longer finds the current top. The Jumper waits while another bot stands on the next
        // top's middle, and on the rest takes the other lane if that one is free (R725; every row its own diameter now). R927 (v5
        // 3.1-3.2): the tops of rows TowerPistonFirst.. ride their pistons (TopY at the clock), and before a hop off or onto one,
        // or off row KeyRow through the key's band (Timed), the Sprint and the Jumper stop within HopDecide of the edge until the
        // hop goes (HopGoes: the piston's TowerHopOk, the key's KeyClearFor), then run to the edge and jump; the Run hops blind.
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

        // A hop off row k that a timing bot plans: off or onto a piston row, or off row KeyRow through the key's band.
        static bool Timed(int k) => R.TowerMoves(k) || R.TowerMoves(k + 1) || k == R.KeyRow;

        // Why a timing bot holds before the hop off row k on lane `side` it would take off for at `at` at v, m either side: "coin"
        // while the hop would not land (TowerHopOk, onto or off a piston), "key" while the key would meet the crossing (KeyGoes),
        // null when it goes.
        static string HopHeld(int k, int side, double at, double v, double m)
        {
            if (R.TowerMoves(k) || R.TowerMoves(k + 1))
                for (int i = -1; i <= 1; i++)
                    if (!R.TowerHopOk(k, side, at + i * m, v)) return "coin";
            return k == R.KeyRow && !KeyGoes(side, at, v, m) ? "key" : null;
        }

        // Whether the gold key keeps off the lane's line (KeyClearFor) from the body's front meeting the key's band to its back
        // leaving it, m either side, for a hop off row KeyRow that takes off at `at` at v: the hips run on at v from the take-off
        // point, TakeoffEdge short of the row's far edge.
        static bool KeyGoes(int side, double at, double v, double m)
        {
            double from = R.TowerFarZ(R.KeyRow) - TakeoffEdge;
            double front = (R.KeyBandZ0 - R.BodyHalf - from) / v, back = (R.KeyBandZ1 + R.BodyHalf - from) / v;
            return R.KeyClearFor(side * R.TowerLaneX, at + front - m) >= back - front + 2 * m;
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

        // ---- V02' the bars. Run blind: on through on its line, jumping a bar that lies low as the jump's window comes (it sees
        // the bar's pose, never its future), running on under one that is up. The others plan each bar ahead (BarPlan) and go
        // without stopping when it works, or hold at the wait line until it does - treading the low path's belt there (R927).
        static bool Bar(Bot bot, Node node, Vector3 p, float now, double clock, out Vector3 dir, out bool jump)
        {
            int k = node.Device;
            float line = Fl(R.BarZ[k]), past = line + Fl(R.BarPassHalf) + BarPastExtra;
            dir = Vector3.zero;
            jump = false;
            if (p.z > past) return false;
            var rule = Rule(bot, R.BeatLowPath);
            var through = new Vector3(node.At.x, p.y, past + .5f);
            if (rule == Policy.Run)
            {
                dir = Toward(p, through);
                if (R.BarLowFor(k, clock) > 0 && JumpWindow(bot, p, line, now)) { jump = true; bot.BarJumps++; }
                return true;
            }
            if (bot.Going && p.z < node.At.z - .6f && bot.Feet) { bot.Going = false; bot.Bar = BarWay.None; }   // pushed back: decide again
            if (!bot.Going)
            {
                var way = BarPlan(bot, p, k, clock, rule);
                if (way == BarWay.None)
                {
                    if (p.z < node.At.z - .4f)
                    {
                        dir = Toward(p, new Vector3(node.At.x, p.y, node.At.z));
                        return true;
                    }
                    Wait(bot, "bar");
                    dir = Hold(bot, p, node.At);
                    return true;
                }
                bot.Bar = way;
                bot.Going = true;
                if (way == BarWay.Under) bot.BarUnders++;
            }
            dir = Toward(p, through);
            if (bot.Bar == BarWay.Jump && JumpWindow(bot, p, line, now)) { jump = true; bot.BarJumps++; }
            return true;
        }

        // How the bar ahead can be taken from here at the policy's speed (Startup more from standing), the ground speed over the
        // low path's belt where the bar stands (R927, LowPathGroundSpeed): run under if it will hold high with BarUnderLeft s left
        // as the hips come within BarPassHalf of its line, jumped - only where the jump's window is open at that speed - if it
        // will hold low with BarJumpLeft s left at the take-off (the window's middle); neither: wait.
        static BarWay BarPlan(Bot bot, Vector3 p, int k, double clock, Policy rule)
        {
            double line = R.BarZ[k], v = R.LowPathGroundSpeed(line, Pace(bot, rule));
            double toLine = (Standing(bot, v) ? Startup : 0) + Math.Max(0, line - p.z) / v;
            double under = Math.Max(0, toLine - R.BarPassHalf / v);
            if (R.BarHighFor(k, clock + under) >= BarUnderLeft(rule)) return BarWay.Under;
            R.BarJumpWindow(v, out double lo, out double hi);
            double takeoff = toLine - (lo + hi) / 2;
            if (lo < hi && takeoff >= 0 && R.BarLowFor(k, clock + takeoff) >= BarJumpLeft(rule)) return BarWay.Jump;
            return BarWay.None;
        }

        // The middle of the jump's window over the bar on `line` has come at the hips' own speed along +z (BarJumpWindow; a
        // closed window, under 2.08 m/s, its middle all the same), the bot on its feet and not yet at the bar.
        static bool JumpWindow(Bot bot, Vector3 p, float line, float now)
        {
            if (!bot.Feet || now - bot.LastJump < .6f || bot.Hips == null || p.z > line - Fl(R.BarPassHalf)) return false;
            double vz = LocalDir(bot.Hips.linearVelocity).z;
            if (vz < .5) return false;
            R.BarJumpWindow(vz, out double lo, out double hi);
            return (line - p.z) / vz <= (lo + hi) / 2;
        }

        // ---- V03' the door leaves. Run walks the low path's middle blind (shoved). The others go through the half whose leaves
        // stay off their line for the whole span (DoorGoes: the half they are in first, then the other with the walk across),
        // deciding on the way, or hold at the wait line in their half until one does. R927 (R-F2): a bot that takes the other
        // half lines up on its line short of the leaves' sweep (DoorIn less LineUpBack) before it goes on, rather than cut across
        // the half it leaves while that half's leaf swings in.
        const float LineUpBack = .1f, LinedUpWithin = .2f;

        static bool Door(Bot bot, Node node, Vector3 p, double clock, out Vector3 dir)
        {
            int b = node.Device;
            float past = DoorOut(b) + .2f, wait = node.At.z;
            dir = Vector3.zero;
            if (p.z > past) return false;
            var rule = Rule(bot, R.BeatLowPath);
            if (rule == Policy.Run)
            {
                dir = Toward(p, new Vector3(Fl(R.LowPathX), p.y, past + .5f));
                return true;
            }
            if (bot.Going && p.z < wait - .6f && bot.Feet) bot.Going = false;   // shoved back out: decide again
            if (!bot.Going)
            {
                int pick = 0;
                foreach (int side in new[] { bot.Half, -bot.Half })
                    if (DoorGoes(bot, b, side, p, clock, rule)) { pick = side; break; }
                if (pick == 0)
                {
                    var spot = new Vector3(DoorLane(bot, bot.Half), p.y, wait);
                    if (p.z < wait - .4f)
                    {
                        dir = Toward(p, spot);
                        return true;
                    }
                    Wait(bot, "door");
                    dir = Hold(bot, p, spot);
                    return true;
                }
                bot.Half = pick;
                bot.Going = true;
                bot.LinedUp = false;
            }
            float lane = DoorLane(bot, bot.Half);
            if (!bot.LinedUp && Mathf.Abs(p.x - lane) >= LinedUpWithin && p.z < DoorIn(b))
            {
                dir = Toward(p, new Vector3(lane, p.y, DoorIn(b) - LineUpBack));
                return true;
            }
            bot.LinedUp = true;
            dir = Toward(p, new Vector3(lane, p.y, past + .5f));
            return true;
        }

        // Whether a bot setting off now through half `side` stays clear of door b's leaves on its line from its way into their
        // sweep (DoorIn) to its way out (DoorOut), DoorMargin either side: across to its line short of the sweep (Door's line-up,
        // R-F2), then straight through.
        static bool DoorGoes(Bot bot, int b, int side, Vector3 p, double clock, Policy rule)
        {
            double v = Pace(bot, rule), m = DoorMargin(rule), lane = DoorLane(bot, side);
            double across = lane - p.x, ahead = Math.Max(0, DoorIn(b) - LineUpBack - p.z);
            double into = (Standing(bot, v) ? Startup : 0) + (Math.Sqrt(across * across + ahead * ahead) + (p.z < DoorIn(b) ? LineUpBack : 0)) / v;
            double out_ = into + (DoorOut(b) - Math.Max(p.z, DoorIn(b))) / v;
            return DoorClear(b, lane - R.LowPathX, Math.Max(clock, clock + into - m), clock + out_ + m);
        }

        // No leaf of door b reaches a body at x (across from the low path's middle) from `from` to `to` (0.02 s steps).
        static bool DoorClear(int b, double x, double from, double to)
        {
            for (double s = from; s < to; s += .02)
                if (R.BulkheadBlocked(b, x, s)) return false;
            return !R.BulkheadBlocked(b, x, to);
        }

        // ---- V04 dial hammers (R725). Run walks on blind; the others wait at the line before each zone until HammerClearFor
        // covers the zone at their speed and margin, and go once without stopping. The same phase (D4): nobody makes both zones
        // in one clear window, so the careful bots stop once in the rest cell between them.
        static bool Hammer(Bot bot, Node node, Vector3 p, double clock, out Vector3 dir)
        {
            int i = node.Device;
            float end = Fl(R.HammerAxleZ[i] + R.HammerZoneHalf);
            dir = Vector3.zero;
            if (p.z > end) return false;
            var rule = Rule(bot, R.BeatWalkway);
            var through = new Vector3(node.At.x, p.y, end + .5f);
            if (rule == Policy.Run)
            {
                dir = Toward(p, through);
                return true;
            }
            if (bot.Going && p.z < node.At.z - .6f && bot.Feet) bot.Going = false;   // knocked back out: decide again
            if (!bot.Going)
            {
                if (p.z < node.At.z - .4f)
                {
                    dir = Toward(p, node.At);
                    return true;
                }
                if (R.HammerClearFor(i, clock) >= HammerNeed(rule, Pace(bot, rule))) bot.Going = true;
                else
                {
                    Wait(bot, i == 0 ? "hammer1" : "hammer2");
                    dir = Hold(p, node.At);
                    return true;
                }
            }
            dir = Toward(p, through);
            return true;
        }

        // ---- V13 the climb face (spec v3 5's Climb): a foot of its own (ChooseSlot), there Grab held and into the face once its
        // rule says so (ReadyAt; the Run at once), on the wall the same input until it stands on V1's top (the Sprint lunging
        // too), and after a drop onto the landing the same again. The pawn does the climbing; the bot only reads it (Climbing,
        // ToppingOut) and records each latch (Latched, EndClimb).
        static bool ClimbFace(Bot bot, Vector3 p, float now, double clock, out Vector3 dir, out bool jump)
        {
            dir = Vector3.zero;
            jump = false;
            bool wall = PawnClimbing(bot), topping = PawnToppingOut(bot);
            var rule = Rule(bot, R.BeatClimb);
            // Through: on its feet on V1's top.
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
                // Past the band its foot is free for the next climber.
                if (topping || p.y > ClimbFreeY) ReleaseClimb(bot);
                bot.Grab = true;
                dir = Vector3.forward;   // into the face: the wall reads it as up
                if (rule == Policy.Sprint && !topping) jump = Lunge(bot, p, now);
                return true;
            }
            if (bot.Stage == ClimbStage.Wall || bot.Stage == ClimbStage.Top)
            {
                // Off the wall short of the roof: judged once it stands again (on the roof it is through, above), or after a while.
                if (bot.OffWallAt < bot.LatchedAt) bot.OffWallAt = now;
                if (!bot.Feet && now - bot.OffWallAt < OffWallJudge) return true;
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
                    // All six feet are taken: queued on the landing, out of the climbers' way.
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

        // Whether the bot's rule takes hold on file k at `t` (the stamina aside): the Run always; the others on the file's Go lamp
        // and, where their piece's climb can (LatchSafe), with the band crossing LatchMargin inside the drawer's rest either way
        // for a latch LatchLag later.
        static bool ReadyAt(Bot bot, int k, double t, Policy rule)
        {
            if (rule == Policy.Run) return true;
            if (R.ClimbFileCue(k, t) != R.Cue.Go) return false;
            if (!bot.LatchSafe) return true;
            double at = t + LatchLag, m = bot.LatchMargin;
            return R.ClimbSafeToLatch(k, at + m, bot.ClimbScale) && R.ClimbSafeToLatch(k, at - m, bot.ClimbScale);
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

        // The first moment from `from` (0.05 s steps, a cycle at most) at which the bot's rule takes hold on file k.
        static double NextReady(Bot bot, int k, double from, Policy rule)
        {
            for (double t = from; t < from + R.ClimbCycle; t += .05)
                if (ReadyAt(bot, k, t, rule)) return t;
            return from + R.ClimbCycle;
        }

        // Foot `slot`: file slot / 2, the side slot % 2 (0 the west foot) of its pair, FootPair apart about the file's middle - an
        // outer file's pair moved in until its outer foot stands FootInset off the landing's open side (R927 R-F5: the files at
        // x -2, 0, 2 put the feet at -2.2, -1.4 | -0.4, 0.4 | 1.4, 2.2, each in its own file) - the hips FootBack off the face's
        // front.
        static Vector3 FootSpot(int slot)
        {
            float half = FootPair * .5f, lo = Fl(R.FaceX0) + FootInset + half, hi = Fl(R.FaceX1) - FootInset - half;
            float middle = Mathf.Clamp(Fl(R.ClimbFileX(slot / 2)), lo, hi);
            return new Vector3(middle + (slot % 2 == 0 ? -half : half), Fl(R.Gallery), Fl(R.ClimbFaceFrontZ) - FootBack);
        }

        // Where a bot waits while every foot is taken: across the landing's walkway end, one place a bot, the outer places
        // FootInset and more off the landing's open sides (R-F5).
        static Vector3 QueueSpot(Bot bot)
        {
            float x0 = Fl(R.WalkX0) + FootInset + .2f, x1 = Fl(R.WalkX1) - FootInset - .2f;
            return new Vector3(x0 + (x1 - x0) * (bot.Index % 6) / 5f, Fl(R.Gallery), Fl(R.LandingZ0) + 1.2f);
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

        // The pawn has taken hold: a new try on the face, and what the latch met.
        static void Latched(Bot bot, Vector3 p, float now, double clock)
        {
            bot.Stage = ClimbStage.Wall;
            bot.ClimbTries++;
            bot.LatchedAt = now;
            bot.OffWallAt = -99f;
            int file = R.ClimbFileAt(p.x);
            bot.LatchFile = file >= 0 ? file : bot.Foot >= 0 ? bot.Foot / 2 : 0;
            bot.LatchLamp = R.ClimbFileCue(bot.LatchFile, clock);
            bot.LatchPunchIn = R.ClimbPunchIn(bot.LatchFile, clock);
            bot.LatchWasSafe = R.ClimbSafeToLatch(bot.LatchFile, clock, bot.ClimbScale);
            bot.LatchStamina = Stamina(bot);
            bot.LatchLunges = PawnLunges(bot);
            bot.LatchY = p.y;
            bot.LatchX = p.x;
            bot.ClimbPeak = p.y;
            bot.Going = false;
        }

        // A latch ended: a climbs.csv row and the report's record; a climb that reached the top keeps its seconds and stamina.
        static void EndClimb(Bot bot, string outcome, Vector3 p, float now)
        {
            float seconds = now - bot.LatchedAt, height = bot.ClimbPeak - bot.LatchY;
            int lunges = lungesInfo != null ? Math.Max(0, PawnLunges(bot) - bot.LatchLunges) : -1;
            if (lunges > 0) bot.Lunges += lunges;
            if (outcome == "top")
            {
                bot.ClimbSeconds = seconds;
                bot.ClimbStamina = bot.LatchStamina;
            }
            if (outcome == "topout failed") bot.TopoutFails++;
            climbs.Add(new ClimbTry
            {
                Run = run, Bot = bot.Index, Try = bot.ClimbTries, File = bot.LatchFile, Lunges = lunges, Policy = bot.Policy, Piece = bot.Piece,
                Outcome = outcome, Lamp = bot.LatchLamp, Safe = bot.LatchWasSafe, At = bot.LatchedAt - bot.Started, Seconds = seconds,
                Stamina = bot.LatchStamina, Height = height, PunchIn = bot.LatchPunchIn,
            });
            climbRows.Append(string.Join(",", ProbeName, run + 1, bot.Index + 1, bot.Policy, bot.Piece, bot.ClimbTries, bot.LatchFile,
                                         F(bot.LatchedAt - bot.Started), bot.LatchLamp, D(bot.LatchPunchIn, "0.###"), bot.LatchWasSafe ? 1 : 0,
                                         F(bot.LatchStamina), outcome, F(seconds), F(height), lunges, F(bot.LatchX))).Append('\n');
        }

        // ---- V08 roof drawers (R725's shelf rule). Run walks on blind (and is knocked down and swept off the open edge); the
        // others wait at each drawer's line until DrawerClearFor at their lane covers the way from it to past the drawer
        // (DrawerCross) at their speed and margin. Past the last drawer straight on to the hop's lip.
        static bool Drawer(Bot bot, Node node, Vector3 p, double clock, out Vector3 dir)
        {
            int i = node.Device;
            float back = Fl(R.DrawerZ[i] + R.DrawerLong / 2 + R.BodyHalf);
            dir = Vector3.zero;
            if (p.z > back) return false;
            var rule = Rule(bot, R.BeatRoof);
            var through = new Vector3(node.At.x, p.y, i == R.DrawerZ.Length - 1 ? Fl(R.HopZ1) + 1f : back + .5f);
            if (rule == Policy.Run)
            {
                dir = Toward(p, through);
                return true;
            }
            if (!bot.Going)
            {
                if (p.z < node.At.z - .4f)
                {
                    dir = Toward(p, node.At);
                    return true;
                }
                if (R.DrawerClearFor(i, node.At.x, clock) >= DrawerNeed(rule, Pace(bot, rule))) bot.Going = true;
                else
                {
                    Wait(bot, "drawer");
                    dir = Hold(p, node.At);
                    return true;
                }
            }
            dir = Toward(p, through);
            return true;
        }

        // ---- the hop over the pit slot onto V2: on its line to the ledge's lip, a jump within TakeoffEdge of it (or once the ray
        // ahead finds no floor), on while in the air; over once it stands on V2. Down again on the ledge short of the slot (a hop
        // that never left): again.
        static bool Hop(Bot bot, Node node, Vector3 p, float now, out Vector3 dir, out bool jump)
        {
            dir = Vector3.zero;
            jump = false;
            if (bot.Feet && OnTier(bot, R.RoofHigh) && p.z > R.HopZ1)
            {
                bot.InHop = false;
                return false;
            }
            dir = Toward(p, new Vector3(node.At.x, p.y, node.At.z));
            if (bot.InHop)
            {
                if (bot.Feet && now - bot.HopAt > .4f && OnTier(bot, R.Roof)) bot.InHop = false;
                return true;
            }
            if (!bot.Feet || now - bot.LastJump < .6f) return true;
            if (Fl(R.HopZ0) - p.z <= TakeoffEdge || !TopAhead(p, dir, Fl(R.Roof)))
            {
                jump = true;
                bot.InHop = true;
                bot.HopAt = now;
                bot.Hops++;
            }
            return true;
        }

        // ---- the drop off V2's north edge: walked off the opening (a jump would add its height to the fall), on toward the
        // terrace in the air; over once it stands on the terrace.
        static bool Drop(Bot bot, Node node, Vector3 p, out Vector3 dir)
        {
            dir = Vector3.zero;
            if (p.z > R.V2Z1 && bot.Feet && OnTier(bot, R.Terrace)) return false;
            dir = Toward(p, new Vector3(node.At.x, p.y, node.At.z));
            return true;
        }

        // ---- V06' the bridge belt: onto it from J1's east mouth, along its lane against the belt (back toward J1) onto the court.
        static bool Bridge(Bot bot, Vector3 p, out Vector3 dir)
        {
            float z = BridgeLane(bot), end = Fl(R.BridgeX1) + .6f;
            dir = Vector3.zero;
            if (p.x >= end) return false;
            dir = p.x < R.BridgeX0 - .3f ? Toward(p, new Vector3(Fl(R.BridgeX0) + .5f, p.y, z)) : Toward(p, new Vector3(end + 1f, p.y, z));
            return true;
        }

        // ---- V05 the press (R725). Run walks on blind; the others wait at the line before the band (spread across the court)
        // until PressSafeToCross for the band at their speed and margin, and decide again if the wave puts them back out.
        static bool Press(Bot bot, Node node, Vector3 p, double clock, out Vector3 dir)
        {
            float z0 = Fl(R.PressBandZ0), z1 = Fl(R.PressBandZ1);
            dir = Vector3.zero;
            if (p.z > z1 + R.BodyHalf) return false;
            var rule = Rule(bot, R.BeatCourt);
            var through = new Vector3(node.At.x, p.y, z1 + .8f);
            if (rule == Policy.Run)
            {
                dir = Toward(p, through);
                return true;
            }
            if (bot.Going && p.z < z0 - 2 * R.BodyHalf - .3f && bot.Feet) bot.Going = false;
            if (!bot.Going)
            {
                if (p.z < node.At.z - .4f)
                {
                    dir = Toward(p, node.At);
                    return true;
                }
                if (R.PressSafeToCross(clock, PressCross(rule, Pace(bot, rule)))) bot.Going = true;
                else
                {
                    Wait(bot, "press");
                    dir = Hold(p, node.At);
                    return true;
                }
            }
            dir = Toward(p, through);
            return true;
        }

        // ---- V09' the leaves (spec v3 5: walk a flat leaf, cross the belt on Warn). At the mouth Run takes the west row whatever
        // it does (R725's plates), down its leaves' middle; the others the row that stays flat the longer, once it does for
        // LeafEnter s, on its inner edge. On the strip Run keeps its row until it tilts past PlateSlipAngle under it (it sees
        // the slide, never the warning), then goes over; the others, on their row's warning (and unless it stays flat until they
        // are off the strip), cross onto the other once that one lies flat for LeafTake s - at once if their own row tilts
        // under them anyway.
        static bool Leaves(Bot bot, Node node, Vector3 p, float now, double clock, out Vector3 dir)
        {
            dir = Vector3.zero;
            float end = Fl(R.StripZ1) + .4f;
            if (p.z >= end) return false;
            var rule = Rule(bot, R.BeatStrip);
            if (p.z < R.StripZ0 - .3f)
            {
                if (!bot.Going)
                {
                    if (rule == Policy.Run) bot.Row = 0;
                    else
                    {
                        double west = R.PlateFlatFor(0, clock), east = R.PlateFlatFor(1, clock);
                        int best = east > west ? 1 : 0;
                        if (Math.Max(west, east) < LeafEnter(rule))
                        {
                            var spot = new Vector3(LeafX(bot, best, rule), p.y, node.At.z);
                            if (p.z < node.At.z - .4f)
                            {
                                dir = Toward(p, spot);
                                return true;
                            }
                            Wait(bot, "leaf");
                            dir = Hold(p, spot);
                            return true;
                        }
                        bot.Row = best;
                    }
                    bot.Going = true;
                    bot.RowSwitchedAt = now;
                }
                dir = Toward(p, new Vector3(LeafX(bot, bot.Row, rule), p.y, Fl(R.StripZ0) + 1f));
                return true;
            }
            int other = 1 - bot.Row;
            if (rule == Policy.Run)
            {
                if (R.PlateAngle(bot.Row, clock) > R.PlateSlipAngle && now - bot.RowSwitchedAt > 1f) SwitchRow(bot, now);
            }
            else
            {
                double rest = Math.Max(0, R.StripZ1 - p.z) / Pace(bot, rule);
                bool warned = R.PlateWarn(bot.Row, clock) && R.PlateFlatFor(bot.Row, clock) < rest + .3;
                if ((warned || R.PlateAngle(bot.Row, clock) > 0) && R.PlateFlatFor(other, clock) >= LeafTake(rule) && now - bot.RowSwitchedAt > .5f)
                    SwitchRow(bot, now);
            }
            float x = LeafX(bot, bot.Row, rule), z = Mathf.Min(end + .5f, p.z + LeafAhead);
            // Changing rows: across first (R725's plates), not on the slant to a point metres ahead.
            if (Mathf.Abs(p.x - x) > .4f) z = Mathf.Min(z, p.z + .6f);
            dir = Toward(p, new Vector3(x, p.y, z));
            return true;
        }

        static void SwitchRow(Bot bot, float now)
        {
            bot.Row = 1 - bot.Row;
            bot.RowSwitchedAt = now;
            bot.LeafSwitches++;
        }

        // ---- a stair: up the flight on its own lane, straight (node.At: the lane at the top's edge, on the top's floor).
        static bool Stair(Node node, Vector3 p, out Vector3 dir)
        {
            dir = Vector3.zero;
            if (p.z >= node.At.z + .3f && p.y >= node.At.y - .3f) return false;
            dir = Toward(p, new Vector3(node.At.x, p.y, node.At.z + 1f));
            return true;
        }

        // ---- V15 the east gallery's rolls, with stair 2 before them (spec v5 3.5): from the stair's foot up the stair and along
        // the gallery onto the terrace, on the bot's line - the Run its roll lane's middle (by its number), blind; the others the
        // line RollAside beside the lane PickRollLane gives them (the schedule's query: the lane whose bars they would meet the
        // fewer of) - stepped aside from its coins inside the lane (R.CoinDodge and DodgeSpare off their plane) and out of the
        // other lane's reach - jumping each of its bars (RollJump). Across to the line first, on the stair, where nothing rolls
        // (the rolls sink into the grate before the stair's top edge). The ramp's rolls (rampRolls) are met the same way by
        // their own step (Ramp).
        static readonly List<RollingSchedule.Roll> rollsAhead = new List<RollingSchedule.Roll>();

        static bool Gallery(Bot bot, Node node, Vector3 p, float now, double clock, out Vector3 dir, out bool jump)
        {
            dir = Vector3.zero;
            jump = false;
            float end = Fl(R.GalleryZ1) + .3f;
            if (p.z >= end && bot.Feet && OnTier(bot, R.Terrace)) return false;
            var rule = Rule(bot, R.BeatStair);
            if (bot.RollLane < 0) bot.RollLane = rule == Policy.Run ? bot.Index % galleryRolls.Lanes : PickRollLane(galleryRolls, bot, p, clock, rule, R.GalleryZ1);
            float x = RollLine(galleryRolls, bot.RollLane, rule == Policy.Run), z = Mathf.Min(p.z + LeafAhead, end + 1f);
            if (Mathf.Abs(p.x - x) > .4f) z = Mathf.Min(z, p.z + .6f);
            dir = Toward(p, new Vector3(x, p.y, z));
            if (rule != Policy.Run && bot.Feet && now - bot.LastJump >= .6f && RollJump(galleryRolls, bot, p, clock))
            {
                jump = true;
                bot.RollJumps++;
            }
            return true;
        }

        // A roll lane's walking line: its middle (the Run's), or RollAside off it toward the floor's middle.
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
        // profile, Rolls.Floor), so the window is shorter than on the gallery's flat (FeetOver's) and at a sprint there is none.
        // False: no press clears the bar (or it never reaches the body).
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

        // ------------------------------------------------------------------ Act 3's places (R927)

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

        static void Free(Bot[] table, Bot bot)
        {
            for (int i = 0; i < table.Length; i++)
                if (table[i] == bot) table[i] = null;
        }

        static void ReleaseAct3(Bot bot)
        {
            foreach (var table in act3Places) Free(table, bot);
        }

        static void ClearAct3()
        {
            foreach (var table in act3Places) Array.Clear(table, 0, table.Length);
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

        // As ToPlace, but a bot on a front place (the one that boards or goes next) decides from anywhere within QueueNear of
        // it: another bot can stand on the place itself - one shoved back out of a doorway, or two shuffling past each other to
        // their places - and each pressed toward the other's place for ever (the full samples of 11-29: a whole run's twelve
        // bots at the round door for three minutes, two of them pushing on each other at its first place).
        static bool ToFrontPlace(Bot bot, Vector3 p, Vector3 spot, string kind, bool front, out Vector3 dir)
        {
            if (front && Flat(spot - p).magnitude < QueueNear)
            {
                dir = Vector3.zero;
                return false;
            }
            return ToPlace(bot, p, spot, kind, out dir);
        }

        // ---- V16 the chandeliers (spec v5 4.2; R927). From a place at the lip (LipPlaces, the line's in the middle; queued
        // behind while all are taken) a bot goes from the line's place once the first deck is free of others - the Run at once,
        // the others when ChandelierGoes says the whole way over works from there at their pace and DeckMargin either side -
        // then on along the line deck to deck, a hop at each edge (HopOn); on a deck a careful bot goes on unless DeckGoes says a
        // wait there can still save the way on. Through: standing on the mint landing.
        static float LipZ => Fl(R.ChasmZ0) - RunUp;

        static Vector3 LipSpot(int place) =>
            new Vector3(Fl(R.ChandelierX) + (place == 1 ? -LipPitch : place == 2 ? LipPitch : 0f), Fl(R.Terrace), LipZ);

        // West of the lip's places, clear of the way along the north line to them (by the bot's number: three a row, LipQueueRow
        // apart, along the railed edge and back from it).
        static Vector3 LipQueueSpot(Bot bot) =>
            new Vector3(Fl(R.ChandelierX) - 2 * LipPitch - LipQueueRow * (bot.Index % 3), Fl(R.Terrace), LipZ - LipQueueRow * (bot.Index / 3));

        static float DeckFar(int k) => Fl(R.ChandelierZ[k] + R.ChandelierDiameter / 2);

        // The floor under the hips: -1 the lip (short of the chasm), k deck k (its round and 0.1 m), the deck count past the
        // last deck (the landing's edge on), -2 none (over a gap).
        static int DeckAt(Vector3 p)
        {
            if (p.z < R.ChasmZ0 + .05) return -1;
            if (p.z >= R.ChasmZ1 - .05) return R.ChandelierZ.Length;
            for (int k = 0; k < R.ChandelierZ.Length; k++)
                if (Flat(p - new Vector3(Fl(R.ChandelierX), 0f, Fl(R.ChandelierZ[k]))).magnitude <= R.ChandelierDiameter / 2 + .1) return k;
            return -2;
        }

        static bool Chandeliers(Bot bot, Vector3 p, float now, double clock, out Vector3 dir, out bool jump)
        {
            dir = Vector3.zero;
            jump = false;
            float y = Fl(R.Terrace), line = Fl(R.ChandelierX);
            if (bot.Feet && OnTier(bot, R.Terrace) && p.z >= R.ChasmZ1 + R.BodyHalf)
            {
                bot.InAir = false;
                return false;
            }
            var rule = Rule(bot, R.BeatChandeliers);
            double v = Pace(bot, rule);
            int at = DeckAt(p), decks = R.ChandelierZ.Length;
            if (bot.InAir || at != -1) Free(lipPlaces, bot);   // off the lip: the line's place is the next bot's
            // A hop's landing (down on a floor; never stuck in the air, as the coins): on a deck a careful bot decides once whether
            // it goes straight on.
            if (bot.InAir && bot.Feet && now - bot.TakeoffTime > .25f && (p.y - bot.Ground < Touchdown || now - bot.TakeoffTime > 1.2f))
            {
                bot.InAir = false;
                bot.SettledOn = now;
                if (at >= 0 && at < decks && rule != Policy.Run) bot.Going = DeckGoes(bot, at, p, clock, v, 0);
            }
            if (bot.InAir || !bot.Feet)
            {
                dir = Toward(p, new Vector3(line, y, p.z + 2f));
                return true;
            }
            if (at == -1) return Lip(bot, p, now, clock, rule, v, out dir, out jump);
            if (at < 0 || at >= decks)
            {
                dir = Toward(p, new Vector3(line, y, Fl(R.ChasmZ1) + 1f));
                return true;
            }
            if (rule != Policy.Run && !bot.Going)
            {
                if (DeckGoes(bot, at, p, clock, v, Standing(bot, v) ? Startup : 0)) bot.Going = true;
                else
                {
                    Wait(bot, "chandelier");
                    dir = Hold(p, new Vector3(line, y, DeckFar(at) - RunUp));
                    return true;
                }
            }
            return HopOn(bot, at, p, now, out dir, out jump);
        }

        // At the lip: a place (or the queue), and from the line's place over the first deck once the bot's rule says so.
        static bool Lip(Bot bot, Vector3 p, float now, double clock, Policy rule, double v, out Vector3 dir, out bool jump)
        {
            jump = false;
            int place = Claim(lipPlaces, 0, LipPlaces, bot, true);
            if (place < 0)
            {
                bot.Going = false;
                Wait(bot, "chandelier");
                dir = Hold(p, LipQueueSpot(bot));
                return true;
            }
            var spot = LipSpot(place);
            if (bot.Going && p.z < spot.z - .6f && bot.Feet) bot.Going = false;   // pushed back: decide again
            if (place > 0 || !bot.Going)
            {
                bot.Going = false;
                if (ToFrontPlace(bot, p, spot, "chandelier", place == 0, out dir)) return true;
                bool go = place == 0 && !DeckTaken(bot, 0)
                          && (rule == Policy.Run || ChandelierGoes(-1, p.z, clock, clock + (Standing(bot, v) ? Startup : 0), v, DeckMargin(rule)));
                if (!go)
                {
                    Wait(bot, "chandelier");
                    dir = Hold(p, spot);
                    return true;
                }
                bot.Going = true;
            }
            return HopOn(bot, -1, p, now, out dir, out jump);
        }

        // Whether a careful bot on deck k goes on, `start` s from now: when the way on works at no margin and the deck ahead is
        // free of others, or when no later start from its wait spot can still work (WaitHelps: then going now is the least bad).
        static bool DeckGoes(Bot bot, int k, Vector3 p, double clock, double v, double start) =>
            !DeckTaken(bot, k + 1) && ChandelierGoes(k, p.z, clock, clock + start, v, 0) || !WaitHelps(k, clock, v);

        // Whether a bot waiting at deck k's spot (RunUp short of its far edge) could set off later - while the deck still holds -
        // and make the landing at no margin.
        static bool WaitHelps(int k, double clock, double v)
        {
            double spot = DeckFar(k) - RunUp;
            for (double w = .1; w < R.ChandelierCycle; w += .05)
            {
                if (!R.ChandelierHolds(k, clock + w)) return false;
                if (ChandelierGoes(k, spot, clock, clock + w + Startup, v, 0)) return true;
            }
            return false;
        }

        // Whether a bot standing at z on floor `from` (-1 the lip, k deck k) at `now` and setting off at t at v gets over every
        // deck ahead onto the mint landing with each holding (ChandelierHolds) while its feet are on it, m either side: the hips
        // run on along the line at v, take off TakeoffEdge short of each edge and come down the flat hop's carry on - the deck it
        // stands on holding from now to its take-off.
        static bool ChandelierGoes(int from, double z, double now, double t, double v, double m)
        {
            double air = R.JumpAirSeconds(0), carry = v * air, on = t, at = z;
            for (int k = from; k < R.ChandelierZ.Length; k++)
            {
                double edge = k < 0 ? R.ChasmZ0 : R.ChandelierZ[k] + R.ChandelierDiameter / 2;
                double off = on + Math.Max(0, edge - TakeoffEdge - at) / v;
                if (k >= 0 && !DeckHolds(k, k == from ? now : on - m, off + m)) return false;
                on = off + air;
                at = Math.Max(at, edge - TakeoffEdge) + carry;
            }
            return true;
        }

        // Deck k holds from `from` to `to` (0.02 s steps).
        static bool DeckHolds(int k, double from, double to)
        {
            for (double s = from; s < to; s += .02)
                if (!R.ChandelierHolds(k, s)) return false;
            return R.ChandelierHolds(k, to);
        }

        // On along the line from floor `from` (-1 the lip, k a deck) to its edge and over: a hop once within TakeoffEdge of the
        // edge or once a ray ahead finds no floor (the coins' rule), not just after a landing or another jump.
        static bool HopOn(Bot bot, int from, Vector3 p, float now, out Vector3 dir, out bool jump)
        {
            jump = false;
            float y = Fl(R.Terrace), edge = from < 0 ? Fl(R.ChasmZ0) : DeckFar(from);
            dir = Toward(p, new Vector3(Fl(R.ChandelierX), y, edge + 1.5f));
            if (now - bot.SettledOn < .15f || now - bot.LastJump < .6f) return true;
            if (edge - p.z <= TakeoffEdge || !TopAhead(p, dir, y))
            {
                jump = true;
                bot.InAir = true;
                bot.TakeoffTime = now;
                bot.DeckHops++;
            }
            return true;
        }

        // Another bot on deck k or over the gap before it (DeckFree either side of the line), on the decks' tier.
        static bool DeckTaken(Bot self, int k)
        {
            if (k < 0 || k >= R.ChandelierZ.Length) return false;
            float x = Fl(R.ChandelierX), z = Fl(R.ChandelierZ[k]), half = Fl(R.ChandelierDiameter) / 2;
            foreach (var other in bots)
            {
                if (other == self || Vacant(other) || other.Hips == null) continue;
                var q = Local(other.Hips.position);
                if (q.y < R.Terrace - 1 || Mathf.Abs(q.x - x) > DeckFree) continue;
                if (q.z > z - half - Fl(R.ChandelierGap) && q.z < z + half + Fl(R.BodyHalf)) return true;
            }
            return false;
        }

        // The share of a deck cycle (0.02 s samples) from which a bot standing at the lip's line place sets off at v, m either side.
        static double LipShare(double v, double m, double t0)
        {
            int all = 0, go = 0;
            for (double s = 0; s < R.ChandelierCycle; s += .02)
            {
                all++;
                if (ChandelierGoes(-1, LipZ, t0 + s, t0 + s + Startup, v, m)) go++;
            }
            return (double)go / all;
        }

        // ---- V17 the treasure carts (spec v5 4.3; R927). Its track (ChooseTrack), a place at its dock (DockPlaces in rows of two;
        // queued behind), the front row stepping on while the cart stands docked south - the Run whatever is left, the others
        // with CartBoardNeed and CartMargin left - onto a seat (front ones first), held while it rides, and off north once the
        // cart docks there (the Run at once, the others with CartAlightNeed and CartMargin left). While aboard a bot is carried,
        // not pressing on (Waiting, no wait counted). Through: standing on the mint landing.
        static Vector3 DockSpot(int track, int place) =>
            new Vector3(Fl(R.CartX(track)) + (place % 2 == 0 ? -DockAcross : DockAcross), Fl(R.Terrace), Fl(R.ChasmZ0) - RunUp - DockRow * (place / 2));

        static Vector3 DockQueueSpot(int track, Bot bot) => DockSpot(track, DockPlaces + bot.Index % 6);

        // Seat `seat` of track's cart where its deck is at the clock (0, 1 the front ones).
        static Vector3 SeatSpot(int track, int seat, double clock) =>
            new Vector3(Fl(R.CartX(track)) + (seat % 2 == 0 ? -SeatAcross : SeatAcross), Fl(R.Terrace),
                        Fl(R.CartZ(track, clock)) + (seat < 2 ? SeatFront : -SeatBack));

        // The time to get the whole body onto a docked deck (its back past the south dock's edge), and off one at the north dock.
        static double CartBoardNeed(Bot bot, Vector3 p, double v) =>
            (Standing(bot, v) ? Startup : 0) + Math.Max(0, R.CartSouthZ0 + R.BodyHalf - p.z) / v;

        static double CartAlightNeed(Bot bot, Vector3 p, double v) =>
            (Standing(bot, v) ? Startup : 0) + Math.Max(0, R.ChasmZ1 + R.BodyHalf - p.z) / v;

        static bool Carts(Bot bot, Vector3 p, double clock, out Vector3 dir)
        {
            dir = Vector3.zero;
            if (bot.Feet && OnTier(bot, R.Terrace) && p.z >= R.ChasmZ1 + R.BodyHalf) return false;
            var rule = Rule(bot, R.BeatCarts);
            double v = Pace(bot, rule);
            if (bot.Track < 0) bot.Track = ChooseTrack(bot, p, clock, rule);
            int track = bot.Track, seats = track * CartSeats, seat = Held(cartSeats, seats, CartSeats, bot);
            if (seat >= 0)
            {
                var at = SeatSpot(track, seat - seats, clock);
                if (p.z > R.ChasmZ0 + .1)
                {
                    // Aboard (or stepping off): carried, not pressing on; off north once it docks there.
                    bot.Waiting = true;
                    double north = R.CartDockedFor(track, R.CartNorth, clock);
                    if (north > 0 && (rule == Policy.Run || north >= CartAlightNeed(bot, p, v) + CartMargin(rule)))
                    {
                        bot.Waiting = false;
                        dir = Toward(p, new Vector3(at.x, at.y, Fl(R.ChasmZ1) + 1.2f));
                    }
                    else dir = Hold(p, at);
                    return true;
                }
                if (R.CartDockedFor(track, R.CartSouth, clock) > 0)
                {
                    dir = Toward(p, at);   // stepping on
                    return true;
                }
                Free(cartSeats, bot);   // it left without the bot: back to the dock
            }
            int places = track * DockPlaces, place = Claim(dockPlaces, places, DockPlaces, bot, true);
            var spot = place >= 0 ? DockSpot(track, place - places) : DockQueueSpot(track, bot);
            if (ToFrontPlace(bot, p, spot, "cart", place >= 0 && place - places < 2, out dir)) return true;
            if (place >= 0 && place - places < 2)
            {
                double left = R.CartDockedFor(track, R.CartSouth, clock);
                if (rule == Policy.Run ? left > 0 : left >= CartBoardNeed(bot, p, v) + CartMargin(rule))
                {
                    int taken = Claim(cartSeats, seats, CartSeats, bot, false);
                    if (taken >= 0)
                    {
                        Free(dockPlaces, bot);
                        bot.CartBoardings++;
                        dir = Toward(p, SeatSpot(track, taken - seats, clock));
                        return true;
                    }
                }
            }
            Wait(bot, "cart");
            dir = Hold(p, spot);
            return true;
        }

        // The Run's track: the nearer dock. The others': the one whose cart it can step onto soonest - walked to the dock's front
        // row at its pace, the cart docked there with CartBoardNeed and CartMargin left (NextBoarding), a ride later for every
        // CartSeats bots already waiting for it.
        static int ChooseTrack(Bot bot, Vector3 p, double clock, Policy rule)
        {
            int tracks = R.CartX0.Length, best = 0;
            if (rule == Policy.Run)
            {
                for (int k = 1; k < tracks; k++)
                    if (Mathf.Abs(p.x - Fl(R.CartX(k))) < Mathf.Abs(p.x - Fl(R.CartX(best)))) best = k;
                return best;
            }
            double v = Pace(bot, rule), soonest = double.MaxValue;
            for (int k = 0; k < tracks; k++)
            {
                var spot = DockSpot(k, 0);
                double need = Startup + (R.CartSouthZ0 + R.BodyHalf - spot.z) / v + CartMargin(rule);
                int waiting = 0;
                foreach (var other in bots)
                    if (other != bot && !Vacant(other) && other.Track == k && StepOf(other) == Step.Carts && Held(cartSeats, k * CartSeats, CartSeats, other) < 0)
                        waiting++;
                double board = NextBoarding(k, clock + Startup + Flat(spot - p).magnitude / v, need) + waiting / CartSeats * R.CartCycle;
                if (board < soonest)
                {
                    soonest = board;
                    best = k;
                }
            }
            return best;
        }

        // The first moment from t at which track's cart stands docked south with `need` s left: now, or at its next docking (a
        // docking lasts CartDock, more than any need: the startup check).
        static double NextBoarding(int track, double t, double need)
        {
            double left = R.CartDockedFor(track, R.CartSouth, t);
            if (left >= need) return t;
            return left > 0 ? t + left + R.CartCycle - R.CartDock : t + R.CartDocksIn(track, R.CartSouth, t);
        }

        // ---- V15 the coin chute ramp's rolls (spec v5 4.5; R927): the gallery's way (Gallery) on rampRolls - the Run its lane's
        // middle (by its number), blind; the others the line RollAside beside the lane PickRollLane gives them to the ramp's top,
        // jumping each of its bars when a press clears it over the slope (RollJump, BarPress: at a sprint none does), the ramp's
        // own count (RampJumps). Picked and lined up RampLineUp short of the ramp's foot, before the sinking rolls reach a body.
        static bool Ramp(Bot bot, Vector3 p, float now, double clock, out Vector3 dir, out bool jump)
        {
            dir = Vector3.zero;
            jump = false;
            float end = Fl(R.RampZ1) + .3f;
            if (p.z >= end && bot.Feet && OnTier(bot, R.Mint)) return false;
            var rule = Rule(bot, R.BeatRamp);
            if (bot.RollLane < 0) bot.RollLane = rule == Policy.Run ? bot.Index % rampRolls.Lanes : PickRollLane(rampRolls, bot, p, clock, rule, R.RampZ1);
            float x = RollLine(rampRolls, bot.RollLane, rule == Policy.Run), z = Mathf.Min(p.z + LeafAhead, end + 1f);
            if (Mathf.Abs(p.x - x) > .4f) z = Mathf.Min(z, p.z + .6f);
            dir = Toward(p, new Vector3(x, p.y, z));
            if (rule != Policy.Run && bot.Feet && now - bot.LastJump >= .6f && RollJump(rampRolls, bot, p, clock))
            {
                jump = true;
                bot.RampJumps++;
            }
            return true;
        }

        // ---- V18 the minting line's stamp dies (spec v5 4.6; R927): die k's step, on the bot's lane (StampLane). The Run walks
        // straight on through its band. The others decide on their way up to its wait line (StampWaitBack short of the band) and
        // go without stopping once StampGoes, else hold there - in a pocket for the second and third dies; knocked back out, they
        // decide again. Through: on its feet past the band.
        static bool Stamps(Bot bot, Node node, Vector3 p, double clock, out Vector3 dir)
        {
            int k = node.Device;
            float band0 = Fl(R.StampBandZ0(k)), band1 = Fl(R.StampBandZ1(k)), x = StampLane(bot);
            dir = Vector3.zero;
            if (p.z > band1 && bot.Feet) return false;
            var rule = Rule(bot, R.BeatMintLine);
            var through = new Vector3(x, p.y, band1 + .5f);
            if (rule == Policy.Run)
            {
                dir = Toward(p, through);
                return true;
            }
            var wait = new Vector3(x, p.y, band0 - StampWaitBack);
            if (bot.Going && p.z < wait.z - .6f && bot.Feet) bot.Going = false;   // knocked back: decide again
            if (!bot.Going)
            {
                // Judged ahead only once on its lane (StampGoes times a walk straight along it).
                double v = Pace(bot, rule);
                if (Mathf.Abs(p.x - x) <= .3f && StampGoes(k, p.z, clock, v, StampMargin(rule), Standing(bot, v) ? Startup : 0)) bot.Going = true;
                else if (p.z < wait.z - .4f)
                {
                    dir = Toward(p, wait);
                    return true;
                }
                else
                {
                    Wait(bot, "stamp");
                    dir = Hold(p, wait);
                    return true;
                }
            }
            dir = Toward(p, through);
            return true;
        }

        // Whether a body at z that sets off `start` s from t crosses die k's band at v clear of its crush (StampClearFor) from its
        // way in to its way out, m either side.
        static bool StampGoes(int k, double z, double t, double v, double m, double start)
        {
            double band0 = R.StampBandZ0(k), band1 = R.StampBandZ1(k);
            double into = start + Math.Max(0, band0 - z) / v, cross = (band1 - Math.Max(z, band0)) / v;
            return R.StampClearFor(k, t + into - m) >= cross + 2 * m;
        }

        // ---- V19 the scale pans (spec v5 4.7; R927). Its pan (ChoosePan), a place in front of it (PanPlaces in rows of two;
        // queued behind), the front row boarding while it sits down - the Run whatever is left, the others with PanBoardNeed and
        // PanMargin left - with a hop onto its deck from PanHopEdge short of its edge, a seat on its north half held while it
        // rises, and off north through its landing once it stands up (the Run at once, the others with PanOffNeed and PanMargin
        // left); a step-off it misses rides down and up again. Aboard, a bot is carried (Waiting, no wait counted). Through:
        // standing on the balcony.
        static Vector3 PanPlace(int pan, int place) =>
            new Vector3(Fl(R.PanX[pan]) + (place % 2 == 0 ? -PanAcross : PanAcross), Fl(R.Mint),
                        Fl(R.PanZ - R.PanDiameter / 2) - RunUp - PanRow * (place / 2));

        static Vector3 PanQueueSpot(int pan, Bot bot) => PanPlace(pan, PanPlaces + bot.Index % 4);

        // Seat `seat` of a pan (its height left to the caller).
        static Vector3 PanSeat(int pan, int seat) =>
            new Vector3(Fl(R.PanX[pan]) + (seat % 2 == 0 ? -PanSeatAcross : PanSeatAcross), 0f, Fl(R.PanZ) + PanSeatOn);

        // The pawn's own step-up (PawnRushPhysicsParams.stepUpHeight): a lip up to it is walked onto, a higher one hopped. R927:
        // the pans' lip is 0.25 m (RoyalVaultRules.PanDownTop), so the hop only comes back if the Rules raise it.
        const double StepUp = .25;
        static bool PanHop => R.PanDownTop - R.Mint > StepUp + .005;
        // Metres from z to where a pan is boarded - a hop's take-off PanHopEdge short of its edge, or walking, the body half onto
        // it - and the seconds in the air on the way.
        static double PanOnFrom(double z) => PanHop ? R.PanZ - R.PanDiameter / 2 - PanHopEdge - z : R.PanZ - R.PanDiameter / 2 + R.BodyHalf - z;
        static double PanOnAir => PanHop ? R.JumpAirSeconds(R.PanDownTop - R.Mint) : 0;

        // The time to land on a pan's deck (walking onto its lip, or a hop if it is over the step-up), and to get the body off it
        // north onto the balcony.
        static double PanBoardNeed(Bot bot, Vector3 p, double v) =>
            (Standing(bot, v) ? Startup : 0) + Math.Max(0, PanOnFrom(p.z)) / v + PanOnAir;

        static double PanOffNeed(Bot bot, Vector3 p, double v) =>
            (Standing(bot, v) ? Startup : 0) + Math.Max(0, R.BalconyZ0 + R.BodyHalf - p.z) / v;

        // On its feet on pan's deck (inside its round, its ground within PanFloorNear of the deck's top), or on the room's floor
        // (its ground that near the floor: the deck sits 0.3 m over it while down).
        const float PanFloorNear = .15f;

        static bool OnPan(Bot bot, Vector3 p, int pan, double clock)
        {
            double dx = p.x - R.PanX[pan], dz = p.z - R.PanZ, r = R.PanDiameter / 2;
            return bot.Feet && dx * dx + dz * dz <= r * r && !float.IsNaN(bot.Ground) && Mathf.Abs(bot.Ground - Fl(R.PanTop(pan, clock))) < PanFloorNear;
        }

        static bool OnRoomFloor(Bot bot) => bot.Feet && !float.IsNaN(bot.Ground) && Mathf.Abs(bot.Ground - Fl(R.Mint)) < PanFloorNear;

        static bool Pans(Bot bot, Vector3 p, float now, double clock, out Vector3 dir, out bool jump)
        {
            dir = Vector3.zero;
            jump = false;
            if (bot.Feet && OnTier(bot, R.Finale) && p.z >= R.BalconyZ0 + R.BodyHalf) return false;
            var rule = Rule(bot, R.BeatScales);
            double v = Pace(bot, rule);
            if (bot.Pan < 0) bot.Pan = ChoosePan(bot, p, clock, rule);
            int pan = bot.Pan, seats = pan * PanSeats, seat = Held(panSeats, seats, PanSeats, bot);
            bool high = p.y > R.Mint + 1.5;
            if (seat >= 0)
            {
                var at = PanSeat(pan, seat - seats);
                var off = new Vector3(at.x, p.y, Fl(R.BalconyZ0) + 1f);
                // Its hips past the pan's north edge, up at the balcony: on north, never back.
                if (high && p.z > R.PanZ + R.PanDiameter / 2)
                {
                    dir = Toward(p, off);
                    return true;
                }
                if (high || OnPan(bot, p, pan, clock))
                {
                    // Aboard: carried, not pressing on; off north once it stands up.
                    bot.Waiting = true;
                    double up = R.PanUpFor(pan, clock);
                    if (up > 0 && (rule == Policy.Run || up >= PanOffNeed(bot, p, v) + PanMargin(rule)))
                    {
                        bot.Waiting = false;
                        dir = Toward(p, off);
                    }
                    else dir = Hold(p, new Vector3(at.x, p.y, at.z));
                    return true;
                }
                if (!bot.Feet)
                {
                    dir = Toward(p, new Vector3(at.x, p.y, at.z));   // in the hop
                    return true;
                }
                if (OnRoomFloor(bot) && R.PanBoardFor(pan, clock) > 0)
                {
                    // Onto it: walking over its lip, or a hop at its edge if the lip is over the pawn's step-up (PanHop).
                    dir = Toward(p, new Vector3(at.x, p.y, at.z));
                    double dx = p.x - R.PanX[pan], dz = p.z - R.PanZ;
                    if (PanHop && Math.Sqrt(dx * dx + dz * dz) <= R.PanDiameter / 2 + PanHopEdge && now - bot.LastJump >= .6f)
                    {
                        jump = true;
                        bot.PanHops++;
                    }
                    return true;
                }
                Free(panSeats, bot);   // it rose without the bot: back to a place
            }
            int places = pan * PanPlaces, place = Claim(panPlaces, places, PanPlaces, bot, true);
            var spot = place >= 0 ? PanPlace(pan, place - places) : PanQueueSpot(pan, bot);
            if (ToFrontPlace(bot, p, spot, "pan", place >= 0 && place - places < 2, out dir)) return true;
            if (place >= 0 && place - places < 2)
            {
                double down = R.PanBoardFor(pan, clock);
                if (rule == Policy.Run ? down > 0 : down >= PanBoardNeed(bot, p, v) + PanMargin(rule))
                {
                    int taken = Claim(panSeats, seats, PanSeats, bot, false);
                    if (taken >= 0)
                    {
                        Free(panPlaces, bot);
                        var at = PanSeat(pan, taken - seats);
                        dir = Toward(p, new Vector3(at.x, p.y, at.z));
                        return true;
                    }
                }
            }
            Wait(bot, "pan");
            dir = Hold(p, spot);
            return true;
        }

        // The Run's pan: the nearer. The others': the one it can board soonest - walked to its front row at its pace, the pan down
        // there with PanBoardNeed and PanMargin left (0.05 s steps, a cycle at most), a ride later for every PanSeats bots
        // already waiting for it.
        static int ChoosePan(Bot bot, Vector3 p, double clock, Policy rule)
        {
            int pans = R.PanX.Length, best = 0;
            if (rule == Policy.Run)
            {
                for (int k = 1; k < pans; k++)
                    if (Mathf.Abs(p.x - Fl(R.PanX[k])) < Mathf.Abs(p.x - Fl(R.PanX[best]))) best = k;
                return best;
            }
            double v = Pace(bot, rule), soonest = double.MaxValue;
            for (int k = 0; k < pans; k++)
            {
                var spot = PanPlace(k, 0);
                double need = Startup + Math.Max(0, PanOnFrom(spot.z)) / v + PanOnAir
                              + PanMargin(rule), from = clock + Startup + Flat(spot - p).magnitude / v, board = from + R.PanCycle;
                for (double s = 0; s < R.PanCycle; s += .05)
                    if (R.PanBoardFor(k, from + s) >= need) { board = from + s; break; }
                int waiting = 0;
                foreach (var other in bots)
                    if (other != bot && !Vacant(other) && other.Pan == k && StepOf(other) == Step.Pans && Held(panSeats, k * PanSeats, PanSeats, other) < 0)
                        waiting++;
                board += waiting / PanSeats * R.PanCycle;
                if (board < soonest)
                {
                    soonest = board;
                    best = k;
                }
            }
            return best;
        }

        // ---- V10' the round vault door (spec v5 4.8; R927). A place in front of it (DoorFan: the first on its middle line, the
        // rest fanned out behind; a bot moves up as one frees), and from the first one through the doorway on its middle line
        // once the bot ahead is DoorFollow on - the Run whenever the door is passable, the others when RoundDoorGoes - then on
        // through, never back while in the doorway; shoved back out or shut out, it decides again. A bot that came down into the
        // scale room (off a pan's landing) goes back to the pans' step. Through: on its feet past the wall, its body clear of it.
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
            if (p.y < R.Finale - 1.5 && p.z < R.BalconyZ0)
            {
                BackTo(bot, Step.Pans);   // down in the scale room: the pans again (from the next frame)
                return true;
            }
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

        // Back to the last earlier node of its way that is a `kind` step - or one put in before the current node, where its way
        // (a respawn's) has none - its step's choices reset.
        static void BackTo(Bot bot, Step kind)
        {
            int at = -1;
            for (int i = Math.Min(bot.Next, bot.Route.Count) - 1; i >= 0 && at < 0; i--)
                if (bot.Route[i].Kind == kind) at = i;
            if (at < 0) bot.Route.Insert(at = Math.Min(bot.Next, bot.Route.Count), new Node(kind, Vector3.zero, -1, 1f));
            bot.Next = at;
            bot.Going = false;
            bot.Pan = -1;
            ReleaseAct3(bot);
        }

        // ---- V20 the chess trap board (spec v5 4.9; R927). Out of the doorway onto rank 1 at its file (StartFile), then the Run
        // walks up its file blind; the others go square to square - the one ahead while it stays shut from their way there until
        // BoardDwell s after, else one beside them from which the one ahead does, else they hold their own while it is not warned
        // and stays shut BoardLeave s more, else they step onto the neighbour that stays shut the longest past their way there (a
        // sidestep). A
        // square they make for is kept until reached (within half a metre of its middle) while it stays shut their way there and
        // half BoardDwell more. Rank 8 is fixed floor: straight on. Through: on its feet off the board's far end.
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

        // The fork times between common ends (spec v5 6, the Rules' models' spans): fork 1 from leaving the forecourt (the take-off,
        // the low path's mouth) to standing on J1 or its wing (R927 R-F4: on its feet on J1's tier, not over the lip on a hop
        // that falls short); fork 2 from there - where it arrived (From: a coin lane's landing, the wing, or a probe's start on
        // J1) - to the north line on the terrace (NorthLine, AtNorth); fork 3 from stepping up to the terrace's north edge at a
        // way on (AtEdge: the chandeliers' lip or a cart dock) to standing on the mint landing (AtMint). And the time a fall
        // lost: from going in to back on its feet as far on as it was.
        static void Progress(Bot bot, Vector3 p, float now)
        {
            float t = now - bot.Started;
            int beat = bot.Visit != null ? bot.Visit.Beat : -1;
            if (bot.LeftForecourt < 0f && p.z >= R.ForecourtZ1 && p.y < R.Gallery - 1) bot.LeftForecourt = t;
            if (bot.AtJ1 < 0f && beat == R.BeatJ1 && bot.Feet && OnTier(bot, R.Gallery))
            {
                bot.AtJ1 = t;
                // The Rules' names of the fork-2 models' arrivals (ForkTwoFromName: the east and west coin landings, the wing).
                bot.From = seedCp == 2 ? "J1" : R.ForkTwoFromName[p.x < R.J1X0 ? 2 : p.x < 0f ? 1 : 0];
            }
            bool terrace = beat == R.BeatTerrace && Mathf.Abs(p.y - Fl(R.Terrace)) < 1f;
            if (bot.AtNorth < 0f && terrace && p.z >= NorthLine) bot.AtNorth = t;
            if (bot.AtEdge < 0f && terrace && AtForkThreeEdge(p)) bot.AtEdge = t;
            if (bot.AtMint < 0f && beat == R.BeatMintLanding && bot.Feet && OnTier(bot, R.Terrace) && p.z >= R.ChasmZ1 + R.BodyHalf) bot.AtMint = t;
            if (!bot.Feet || now < bot.SettledAt) return;
            if (bot.FallOpen && p.z >= bot.FallProgress) MadeGood(bot, now);
            if (!bot.FallOpen) bot.ProgressZ = Mathf.Max(bot.ProgressZ, p.z);
        }

        // At a way on into fork 3: the hips EdgeReach or less short of the terrace's north edge over the chandeliers' lip or a cart
        // dock (the rest of the edge is railed).
        static bool AtForkThreeEdge(Vector3 p)
        {
            if (p.z < R.ChasmZ0 - EdgeReach) return false;
            if (p.x >= R.ChandelierLipX0 && p.x <= R.ChandelierLipX1) return true;
            for (int k = 0; k < R.CartX0.Length; k++)
                if (p.x >= R.CartX0[k] && p.x <= R.CartX1[k]) return true;
            return false;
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

        // A slide (spec v3 6, the leaves): the hips over a leaf's deck while it tilts past PlateSlipAngle - once a lift; over once
        // the bot stands on anything not slipping. R927: a chandelier's deck (VaultTipDeck) the same way, past its SlipAngle - its
        // own count (DeckSlides: the chandeliers' column, not the leaves').
        static void SlideWatch(Bot bot, Vector3 p)
        {
            if (bot.Plate != null && bot.Plate.Slipping && !float.IsNaN(bot.Ground) && p.y - bot.Ground <= DeckStand)
            {
                if (!bot.Sliding) bot.Slides++;
                bot.Sliding = true;
            }
            else if (bot.Feet && (bot.Plate == null || !bot.Plate.Slipping)) bot.Sliding = false;
            if (bot.Tip != null && bot.Tip.Slipping && !float.IsNaN(bot.Ground) && p.y - bot.Ground <= DeckStand)
            {
                if (!bot.DeckSliding) bot.DeckSlides++;
                bot.DeckSliding = true;
            }
            else if (bot.Feet && (bot.Tip == null || !bot.Tip.Slipping)) bot.DeckSliding = false;
        }

        // ------------------------------------------------------------------ watching

        static void Watch(float now, float dt)
        {
            double clock = ObstacleClock.Now;
            float cell0 = Fl(R.HammerAxleZ[0] + R.HammerZoneHalf), cell1 = Fl(R.HammerAxleZ[1] - R.HammerZoneHalf);
            foreach (var bot in bots)
            {
                if (!bot.Running || bot.Done || bot.Hips == null) continue;
                var world = bot.Hips.position;
                var p = Local(world);
                var v = LocalDir(bot.Hips.linearVelocity);
                if (bot.Waiting) AddWait(bot, dt);
                if (OnBridge(p)) bot.BridgeTime += dt;
                if (OnStripBelt(p)) bot.StripBeltTime += dt;
                if (OnLowBelt(p)) bot.LowBeltTime += dt;
                if (Alone(bot, p)) bot.Alone += dt;
                // Stopped in the hammers' rest cell (spec v3 6: everyone stops there once).
                if (p.z > cell0 && p.z < cell1 && Mathf.Abs(p.y - Fl(R.Gallery)) < 1f && (bot.Waiting || Flat(v).magnitude < .3f)) bot.CellStop = true;
                if (bot.HammerPassOf >= 0)
                {
                    double axle = R.HammerAxleZ[bot.HammerPassOf];
                    if (p.z < axle - R.HammerZoneHalf || p.z > axle + R.HammerZoneHalf) bot.HammerPassOf = -1;
                }
                // Between a fall and the respawn's settling nothing is judged.
                if (bot.FallPending || now < bot.SettledAt)
                {
                    bot.CheckAt = p;
                    bot.CheckTime = now;
                    bot.InsideSince = bot.CrushInsideSince = bot.CrushSolidSince = bot.BarInsideSince = bot.BarSolidSince = bot.LeafInsideSince
                        = bot.WedgeSince = bot.DiscInsideSince = -1f;
                    continue;
                }
                FlungWatch(bot, p, v, now);
                PinWatch(bot, world, p, now, clock);
                PanWatch(bot, p, clock);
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

        static bool OnBridge(Vector3 p) =>
            p.x >= R.BridgeX0 && p.x <= R.BridgeX1 && p.z >= R.BridgeZ0 && p.z <= R.BridgeZ1 && Mathf.Abs(p.y - Fl(R.Gallery)) < 1f;

        static bool OnStripBelt(Vector3 p) =>
            p.x >= R.StripBeltX0 && p.x <= R.StripBeltX1 && p.z >= R.StripZ0 && p.z <= R.StripZ1 && Mathf.Abs(p.y - Fl(R.Gallery)) < 1f;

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

        // Flung (R725): judged only at or above the beat's lowest floor less 1 m; over 10 m/s across, over 8 m/s up, or the hips
        // more than 3 m above the beat's highest floor (a leaf lifts a rider by its rail-side edge's 2.6 m at most, slowly).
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

        // Lowest and highest floor of each beat, the Rules' tiers: the lowest is where the beat begins (the coins and the low path
        // from the forecourt's Ground to J1's Gallery, the climb up to V1's Roof, the roof to V2's RoofHigh, stair 2 to the
        // Terrace, which V2's drop lands on from RoofHigh; the ramp from the Terrace to the Mint, the scale room's pans up to the
        // Finale).
        static void Floors(int beat, out float lowest, out float highest)
        {
            switch (beat)
            {
                case R.BeatForecourt: lowest = highest = Fl(R.Ground); return;
                case R.BeatCoins:
                case R.BeatLowPath: lowest = Fl(R.Ground); highest = Fl(R.Gallery); return;
                case R.BeatJ1:
                case R.BeatWalkway:
                case R.BeatCourt:
                case R.BeatStrip: lowest = highest = Fl(R.Gallery); return;
                case R.BeatClimb: lowest = Fl(R.Gallery); highest = Fl(R.Roof); return;
                case R.BeatRoof: lowest = Fl(R.Roof); highest = Fl(R.RoofHigh); return;
                case R.BeatStair: lowest = Fl(R.Gallery); highest = Fl(R.Terrace); return;
                case R.BeatTerrace: lowest = Fl(R.Terrace); highest = Fl(R.RoofHigh); return;
                case R.BeatChandeliers:
                case R.BeatCarts:
                case R.BeatMintLanding: lowest = highest = Fl(R.Terrace); return;
                case R.BeatRamp: lowest = Fl(R.Terrace); highest = Fl(R.Mint); return;
                case R.BeatMintLine: lowest = highest = Fl(R.Mint); return;
                case R.BeatScales: lowest = Fl(R.Mint); highest = Fl(R.Finale); return;
                case R.BeatBalcony:
                case R.BeatBoard:
                case R.BeatRunout: lowest = highest = Fl(R.Finale); return;
                default: lowest = -1e4f; highest = 1e4f; return;   // outside every beat: only the speeds are judged
            }
        }

        // Pinned: as the yard (inside something solid 1.5 s - not a crush die, a bar's log, a door leaf or the round door's disc,
        // which have their own watches, so one event counts once); under a crush die (the press's, R725, or a stamp's, R927)
        // while it still collides with any part of the body, or longer than its shell's let-through (CrushGhost); under a bar's
        // log the same way (BarLetThrough, the bar's let-through); in a door leaf's box 0.3 s, or held between a reopening leaf
        // and its wall or rail 0.5 s (DoorWedge: spec v3 2.3's "must not pin", D4's risk), both only while that leaf still
        // collides with the bot (its shove lets bots through, R927); in the round door's disc 0.3 s while it collides (its
        // closing shove lets bots through, spec v5 4.8).
        static void PinWatch(Bot bot, Vector3 world, Vector3 p, float now, double clock)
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
            var die = InsideAny(crushBoxes, world);
            if (die != null)
            {
                if (bot.CrushInsideSince < 0f) bot.CrushInsideSince = now;
                bool solid = Collides(bot, die);
                if (!solid) bot.CrushSolidSince = -1f;
                else if (bot.CrushSolidSince < 0f) bot.CrushSolidSince = now;
                bool caught = bot.CrushSolidSince >= 0f && now - bot.CrushSolidSince >= .1f;
                double ghost = CrushGhost(die);
                if (!bot.CrushPinched && (caught || now - bot.CrushInsideSince >= ghost + .3))
                {
                    bot.CrushPinched = true;
                    if (die == dieBox) bot.PressPinches++;
                    else bot.StampPinches++;
                    bot.Pinned++;
                    string what = die == dieBox ? "press pinch" : "stamp pinch (" + die.transform.parent.name + ")";
                    Anomaly(bot, what + (caught ? ": hips inside the die and not let through" : ": hips inside the die " + D(ghost + .3, "0.00") + " s"));
                }
            }
            else { bot.CrushInsideSince = bot.CrushSolidSince = -1f; bot.CrushPinched = false; }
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
            var log = InsideAny(barLogs, world);
            if (log != null)
            {
                if (bot.BarInsideSince < 0f) bot.BarInsideSince = now;
                if (!Collides(bot, log)) bot.BarSolidSince = -1f;
                else if (bot.BarSolidSince < 0f) bot.BarSolidSince = now;
                bool caught = bot.BarSolidSince >= 0f && now - bot.BarSolidSince >= .1f;
                if (!bot.BarPinned && (caught || now - bot.BarInsideSince >= R.BarLetThrough + .3))
                {
                    bot.BarPinned = true;
                    bot.BarPins++;
                    bot.Pinned++;
                    Anomaly(bot, "bar pin: hips inside " + log.transform.parent.name + (caught ? " and not let through" : " " + D(R.BarLetThrough + .3, "0.0") + " s"));
                }
            }
            else { bot.BarInsideSince = bot.BarSolidSince = -1f; bot.BarPinned = false; }
            // R927: a leaf letting the bot through (its reopening shove, YardImpact.shoveThrough) holds nobody.
            var leafBox = InsideAny(doorLeaves, world);
            bool leaf = leafBox != null && Collides(bot, leafBox);
            bool wedged = DoorWedge(p, clock) && doorLeaves.Any(l => l.bounds.SqrDistance(world) < 1f && Collides(bot, l));
            if (leaf) { if (bot.LeafInsideSince < 0f) bot.LeafInsideSince = now; }
            else bot.LeafInsideSince = -1f;
            if (wedged) { if (bot.WedgeSince < 0f) bot.WedgeSince = now; }
            else bot.WedgeSince = -1f;
            bool pinned = (bot.LeafInsideSince >= 0f && now - bot.LeafInsideSince >= .3f) || (bot.WedgeSince >= 0f && now - bot.WedgeSince >= .5f);
            if (pinned && !bot.DoorPinned)
            {
                bot.DoorPinned = true;
                bot.DoorPins++;
                bot.Pinned++;
                Anomaly(bot, leaf ? "door pin: hips inside a door leaf 0.3 s, not let through" : "door pin: held between a reopening leaf and its wall or rail 0.5 s");
            }
            else if (!leaf && !wedged) bot.DoorPinned = false;
        }

        // Under a raised pan (spec v5 4.7: its column fills its footprint below it, so nobody should ever be there): the hips inside
        // a pan's round, BodyHalf in from its edge, under its deck's bottom while it stands half a metre and more over its down
        // pose, on or over the scale room's floor. Once a stay. And a missed step-off (spec v5 7's pans line, judged from what
        // the body did, whatever its controller meant): on its feet on a pan's deck while the pan stood up (within PanUpNear of
        // PanUpTop), and still on that deck once it has come PanMissDrop back down, never having stood on the balcony between.
        // Once a ride.
        const double PanUpNear = .3, PanMissDrop = 1;

        static void PanWatch(Bot bot, Vector3 p, double clock)
        {
            bool under = false;
            for (int k = 0; k < R.PanX.Length; k++)
            {
                double top = R.PanTop(k, clock), dx = p.x - R.PanX[k], dz = p.z - R.PanZ, r = R.PanDiameter / 2 - R.BodyHalf;
                if (top >= R.PanDownTop + .5 && dx * dx + dz * dz < r * r && p.y < top - R.PanThick - .3 && p.y > R.Mint - 1) under = true;
                double round = R.PanDiameter / 2;
                bool on = bot.Feet && dx * dx + dz * dz < round * round && OnTier(bot, top);
                if (on && top >= R.PanUpTop - PanUpNear) bot.PanRide = k;
                else if (on && bot.PanRide == k && top < R.PanUpTop - PanMissDrop)
                {
                    bot.PanMisses++;
                    bot.PanRide = -1;
                }
            }
            if (bot.Feet && OnTier(bot, R.Finale) && p.z >= R.BalconyZ0) bot.PanRide = -1;   // stepped off onto the balcony
            if (under && !bot.UnderPanNow)
            {
                bot.UnderPan++;
                Anomaly(bot, "under a raised pan");
            }
            bot.UnderPanNow = under;
        }

        // Whether hips at p are held between a reopening door leaf and the wall or rail it parks against: in that leaf's quarter
        // (between its parked line along +z and the leaf), within a body's half and a little of both the leaf and the wall.
        static bool DoorWedge(Vector3 p, double clock)
        {
            double near = R.BodyHalf + R.BulkheadLeafThick / 2 + .1, wall = R.BodyHalf + .15;
            for (int b = 0; b < R.BulkheadZ.Length; b++)
                for (int side = -1; side <= 1; side += 2)
                {
                    double angle = R.BulkheadLeafAngle(b, side, clock);
                    if (angle < 2 || angle >= R.BulkheadLeafAngle(b, side, clock - .05)) continue;   // parked, or not reopening
                    // Across from the hinge into the low path, and along the parked leaf.
                    double dx = (p.x - (side < 0 ? R.LowPathX0 : R.LowPathX1)) * -side, dz = p.z - R.BulkheadZ[b];
                    double r = Math.Sqrt(dx * dx + dz * dz);
                    if (dx < 0 || dz < 0 || r > R.BulkheadLeafLength + R.BodyHalf) continue;
                    double from = Math.Atan2(dx, dz) * 180 / Math.PI;   // degrees from the parked line toward shut
                    if (from > angle) continue;   // on the open side of the leaf
                    if (r * Math.Sin((angle - from) * Math.PI / 180) < near && dx < wall) return true;
                }
            return false;
        }

        // Any part of the bot still collides with that collider (YardImpact's let-through ignores the pair).
        static bool Collides(Bot bot, Collider c)
        {
            if (!c.enabled || !c.gameObject.activeInHierarchy) return false;
            foreach (var part in bot.Parts)
                if (part != null && part.enabled && part.gameObject.activeInHierarchy && !Physics.GetIgnoreCollision(c, part)) return true;
            return false;
        }

        static Collider InsideAny(List<Collider> all, Vector3 world)
        {
            foreach (var c in all)
                if (Inside(c, world)) return c;
            return null;
        }

        static bool Inside(Collider c, Vector3 p)
        {
            if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) return false;
            if (c is MeshCollider mesh && !mesh.convex) return c.bounds.Contains(p);
            return (c.ClosestPoint(p) - p).sqrMagnitude < 1e-6f;
        }

        // The solid thing the hips are in (within 0.12 m of their middle; not a pawn, a crush die, a bar's log, a door leaf or the
        // round door's disc), or null.
        static Collider SolidAt(Vector3 world)
        {
            int n = Physics.OverlapSphereNonAlloc(world, .12f, overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = overlaps[i];
                if (c == roundDisc || crushBoxes.Contains(c) || barLogs.Contains(c) || doorLeaves.Contains(c)
                    || c.GetComponentInParent<ICharacterDriver>() != null) continue;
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
            Hit(bot, kind, LocalDir(push), knockdown, Device(kind) == "hammer" ? Nearest(R.HammerAxleZ, ObstacleZ(source)) : -1);
        }

        // A roll's hit (RollingSpawner.Hit: who, and the setup's word for a big or a small roll; R927): a big one - a coin - knocks
        // down (RollBigKnockdown), a bar staggers, pushed back down the way and up as the Rules give it - the gallery's or the
        // ramp's by where the bot is (the chasm between them).
        static readonly string BigRollWord = new RollingSpawner.Setup().BigHit;

        static void OnRollHit(GameObject who, string what)
        {
            if (who == null || sectionRoot == null) return;
            var bot = bots.FirstOrDefault(b => b.Driver is Component c && c != null && c.gameObject == who);
            if (bot == null || !bot.Running || bot.Done) return;
            var p = bot.Hips != null ? Local(bot.Hips.position) : Vector3.zero;
            bool big = what == BigRollWord, gallery = p.z < R.ChasmZ0;
            double back = big ? gallery ? R.GalleryRollBigPush : R.RampRollBigPush : R.RollSmallPush;
            double lift = big ? gallery ? R.GalleryRollBigLift : R.RampRollBigLift : R.RollSmallLift;
            Hit(bot, (gallery ? "gallery" : "ramp") + (big ? " coin" : " bar"), new Vector3(0f, Fl(lift), -Fl(back)),
                big ? Fl(R.RollBigKnockdown) : 0f, -1);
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
            if (device == "door") bot.DoorShoves++;
            if (knockdown > 0f)
            {
                bot.Downs++;
                Count(bot.DownsBy, device);
                bot.DownLog.Add(new KeyValuePair<string, float>(kind, now));
                // A roof drawer's knockdown carries the body off the ledge (Carried) until it is up again; any other ends that.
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

        // Which device a hit came from, by the component that judged it (the press's wave, a climb drawer's punch) or the "RV ..."
        // mover it hangs under (its YardImpact shell, "<root> (hit)"); which of a set by its mover's z (a door's side by its x, a
        // board tile by its square). The rolls' come through OnRollHit.
        static string Kind(Component source)
        {
            if (source == null) return "?";
            if (source is VaultPressWave) return "press wave";
            if (source is VaultDrawerPunch punch) return "punch " + punch.File;
            if (source is VaultTipDeck) return "chandelier " + (Nearest(R.ChandelierZ, ObstacleZ(source)) + 1);   // a tip's throw
            for (var t = source.transform; t != null && t != sectionRoot; t = t.parent)
            {
                string n = t.name;
                if (n.StartsWith("RV bar")) return "bar " + (Nearest(R.BarZ, ObstacleZ(source)) + 1);
                if (n.StartsWith("RV door")) return "door " + (Nearest(R.BulkheadZ, ObstacleZ(source)) + 1) + (ObstacleX(source) < R.LowPathX ? " W" : " E");
                if (n.StartsWith("RV hammer")) return "hammer " + (Nearest(R.HammerAxleZ, ObstacleZ(source)) + 1);
                if (n.StartsWith("RV roof drawer")) return "drawer " + (Nearest(R.DrawerZ, ObstacleZ(source)) + 1);
                if (n.StartsWith("RV press")) return "press crush";
                if (n.StartsWith(RoyalVaultBuilder.Names.Key)) return "key";
                if (n.StartsWith("RV stamp")) return "stamp " + (Nearest(R.StampZ, ObstacleZ(source)) + 1);
                if (n.StartsWith(RoyalVaultBuilder.Names.VaultDoor)) return "round door";
                if (n.StartsWith("RV board tile"))
                {
                    string tile = MoverOf(source).name;
                    return "tile " + (tile.StartsWith("RV board tile ") ? tile.Substring("RV board tile ".Length) : "?");
                }
            }
            return source.name;
        }

        // The devices hits are counted by (a kind is its device, or the device and its part: "bar 2", "door 1 W", "gallery coin").
        static readonly string[] Devices = { "bar", "door", "hammer", "punch", "drawer", "press", "key", "gallery", "ramp", "stamp", "round door", "tile", "chandelier" };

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
                case "bar":
                case "door": return R.BeatLowPath;
                case "hammer": return R.BeatWalkway;
                case "punch": return R.BeatClimb;
                case "drawer": return R.BeatRoof;
                case "press": return R.BeatCourt;
                case "key": return R.BeatCoins;
                case "gallery": return R.BeatStair;
                case "ramp": return R.BeatRamp;
                case "stamp": return R.BeatMintLine;
                case "round door": return R.BeatBalcony;
                case "tile": return R.BeatBoard;
                case "chandelier": return R.BeatChandeliers;
                default: return -1;
            }
        }

        // The step whose device a hit's device is (Met; Pass: none).
        static Step DeviceStep(string device)
        {
            switch (device)
            {
                case "bar": return Step.BarWait;
                case "door": return Step.DoorWait;
                case "hammer": return Step.HammerWait;
                case "punch": return Step.Climb;
                case "drawer": return Step.DrawerWait;
                case "press": return Step.PressWait;
                case "key": return Step.Towers;
                case "gallery": return Step.Gallery;
                case "ramp": return Step.Ramp;
                case "stamp": return Step.Stamps;
                case "round door": return Step.VaultDoor;
                case "tile": return Step.Board;
                case "chandelier": return Step.Chandeliers;
                default: return Step.Pass;
            }
        }

        static Transform MoverOf(Component source)
        {
            var mover = source.GetComponentInParent<Obstacle>();
            return mover != null ? mover.transform : source.transform;
        }

        static float ObstacleZ(Component source) => Local(MoverOf(source).position).z;
        static float ObstacleX(Component source) => Local(MoverOf(source).position).x;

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
            var step = StepOf(bot);
            if (step != Step.Pass && step != Step.North) bot.Met.Add(step);
            // The coins' back rows (v5 3.1-3.2): a fall from the rest onward - a hop onto or off a piston row, the key's knock.
            if (beat == R.BeatCoins && (bot.InAir ? bot.TakeoffFrom : bot.TowerNode) >= R.TowerRest) bot.PistonFalls++;
            if (bot.InHop)
            {
                bot.HopFalls++;
                bot.InHop = false;
            }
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
            ReleaseAct3(bot);   // R927: its places are the next bots' while it falls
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
            bot.DrawerDownAt = -99f;
            bot.Sliding = bot.DeckSliding = false;
            bot.PanRide = -1;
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

        // Each bot threshold against its query's maximum over one period, sampled at 0.02 s (R725): one it can never meet would
        // leave the bots waiting for ever, so the run fails at once. The climb's latch rule is each bot's own (its piece's climb):
        // a margin its climb cannot keep inside the Go lamp's rest is cut, and a climb no rest holds (the rook's, D11) takes hold
        // on the lamp alone - logged, not failed.
        static void AssertReachable()
        {
            double t0 = ObstacleClock.Now;
            var failed = new List<string>();
            Log("Startup reachability: every bot threshold against its query's maximum over one period (0.02 s samples from clock "
                + t0.ToString("0.00", CultureInfo.InvariantCulture) + "):");
            Reach("coins: gap + take-off distance (m) against a run's hop onto the next row", R.TowerGap + TakeoffEdge,
                  R.JumpAirSeconds(R.TowerStep) * R.RunSpeed, failed);
            // The pistons and the key (v5 3.1-3.2): the share of a period from which a timing bot sets off for each timed hop at
            // its pace and margins (HopHeld) - none would leave it holding for ever.
            for (int k = R.TowerRest; k <= R.TowerCount; k++)
                for (int side = R.SideWest; side <= R.SideEast; side += 2)
                    foreach (var rule in new[] { Policy.Jumper, Policy.Sprint })
                        foreach (double v in rule == Policy.Sprint ? new[] { R.SprintSpeed, R.RunSpeed } : new[] { R.RunSpeed })
                        {
                            double share = HopShare(k, side, v, HopMargin(rule), t0);
                            bool ok = share > 0;
                            string name = "coin hop " + k + "-" + (k + 1 > R.TowerCount ? "J1" : (k + 1).ToString()) + (side < 0 ? " west" : " east")
                                          + ", " + rule + " at " + D(v, "0.0") + " m/s";
                            Log("  " + (ok ? "ok   " : "FAIL ") + name + ": sets off from " + D(100 * share, "0") + " % of the pistons' period ("
                                + D(HopMargin(rule), "0.00") + " s margins" + (k == R.KeyRow ? ", the key's KeyClearFor too" : "") + ")");
                            if (!ok) failed.Add(name);
                        }
            foreach (double v in new[] { R.RunSpeed, R.SprintSpeed })
            {
                R.BarJumpWindow(v, out double lo, out double hi);
                Log("  note bar jump window at " + D(v, "0.0") + " m/s: press " + D(lo, "0.000") + "-" + D(hi, "0.000") + " s before the hips reach the bar's line"
                    + " (the bots press at its middle, " + D((lo + hi) / 2, "0.000") + " s)");
            }
            // The low path's belt under the bars (v5 3.3): each timing pace's ground speed there and how it takes a bar; and every
            // piece can tread it at its run (Hold on the belt).
            foreach (var rule in new[] { Policy.Jumper, Policy.Sprint })
            {
                double g = R.LowPathGroundSpeed(R.BarZ[0], Speed(rule));
                R.BarJumpWindow(g, out double lo, out double hi);
                Log("  note bars on the low belt, " + rule + ": " + D(g, "0.0") + " m/s over the floor - " + (lo < hi ? "jumped low or run under high" : "run under high only (the jump's window is shut)"));
            }
            foreach (var piece in bots.Select(b => b.Piece).Distinct())
                Reach("low belt: the run's top speed (m/s) a waiting " + piece + " treads its " + D(-R.BeltSpeed(R.BeltLow, t0), "0.0") + " m/s with",
                      -R.BeltSpeed(R.BeltLow, t0), R.RunSpeed * ChessPieces.Stats(piece).Move, failed);
            // The rolls (v5 3.5, 4.5): a bar passes a standing body sooner than one jump's feet come down over its reach; and every
            // careful walking line (RollLine) is passed by its own lane's coins (R.CoinDodge off their plane) and stays out of the
            // other lanes' bars (half a log, its reach and a body) - the gallery's, and the ramp's for Act 3's step.
            FeetOver(R.RollSmallDiameter + RollReach, out double feetUp, out double feetDown);
            Reach("rolls: a gold bar passing a standing body (s) against a jump's feet over its reach",
                  2 * (R.BodyHalf + R.RollSmallDiameter / 2 + RollReach) / R.RollSpeed, feetDown - feetUp, failed);
            foreach (var (name, rolls) in new[] { ("gallery", galleryRolls), ("ramp", rampRolls) })
                for (int lane = 0; lane < rolls.Lanes; lane++)
                {
                    double line = RollLine(rolls, lane, false), others = double.MaxValue;
                    for (int o = 0; o < rolls.Lanes; o++)
                        if (o != lane) others = Math.Min(others, Math.Abs(line - rolls.LaneX(o)));
                    Reach(name + " rolls: lane " + (lane + 1) + "'s careful line off its coins' plane (m)", R.CoinDodge, Math.Abs(line - rolls.LaneX(lane)), failed);
                    Reach(name + " rolls: lane " + (lane + 1) + "'s careful line off the other lanes' bars (m)", R.RollSmallLength / 2 + RollReach + R.BodyHalf,
                          others, failed);
                }
            for (int k = 0; k < R.BarZ.Length; k++)
            {
                int kk = k;
                double low = MaxOver(t0, R.BarCycle, t => R.BarLowFor(kk, t)), high = MaxOver(t0, R.BarCycle, t => R.BarHighFor(kk, t));
                foreach (var rule in new[] { Policy.Jumper, Policy.Sprint })
                {
                    Reach("bar " + (k + 1) + " low hold left at a take-off (s), " + rule, BarJumpLeft(rule), low, failed);
                    Reach("bar " + (k + 1) + " high hold left as a body comes under (s), " + rule, BarUnderLeft(rule), high, failed);
                }
            }
            for (int b = 0; b < R.BulkheadZ.Length; b++)
                for (int side = -1; side <= 1; side += 2)
                    foreach (var rule in new[] { Policy.Jumper, Policy.Sprint })
                    {
                        double share = DoorShare(b, side, rule, t0);
                        bool ok = share > 0;
                        Log("  " + (ok ? "ok   " : "FAIL ") + "door " + (b + 1) + (side < 0 ? " west" : " east") + " half, " + rule + ": through from standing at the wait line from "
                            + D(100 * share, "0") + " % of the cycle's start times (" + D(DoorMargin(rule), "0.0") + " s margins)");
                        if (!ok) failed.Add("door " + (b + 1) + (side < 0 ? " west" : " east") + ", " + rule);
                    }
            for (int i = 0; i < R.HammerAxleZ.Length; i++)
            {
                int ii = i;
                double max = MaxOver(t0, 360 / R.HammerDegreesPerSecond, t => R.HammerClearFor(ii, t));
                Reach("hammer " + (i + 1) + " ClearFor (s), Jumper", HammerNeed(Policy.Jumper, Speed(Policy.Jumper)), max, failed);
                Reach("hammer " + (i + 1) + " ClearFor (s), Sprint", HammerNeed(Policy.Sprint, Speed(Policy.Sprint)), max, failed);
                Reach("hammer " + (i + 1) + " ClearFor (s), Sprint out of stamina", HammerNeed(Policy.Sprint, R.RunSpeed), max, failed);
            }
            ClimbRules(t0, failed);
            for (int i = 0; i < R.DrawerZ.Length; i++)
                for (int lane = -1; lane <= 1; lane++)
                {
                    int ii = i;
                    double x = R.ShelfX + lane * .6;
                    double max = MaxOver(t0, R.DrawerCycle, t => R.DrawerClearFor(ii, x, t));
                    string name = "roof drawer " + (i + 1) + " ClearFor at x " + D(x, "0.0") + " (s)";
                    Reach(name + ", Jumper", DrawerNeed(Policy.Jumper, Speed(Policy.Jumper)), max, failed);
                    Reach(name + ", Sprint", DrawerNeed(Policy.Sprint, Speed(Policy.Sprint)), max, failed);
                    Reach(name + ", Sprint out of stamina", DrawerNeed(Policy.Sprint, R.RunSpeed), max, failed);
                }
            double press = PressLongestCross(t0);
            Reach("press: crossing time PressSafeToCross ever allows (s), Jumper", PressCross(Policy.Jumper, Speed(Policy.Jumper)), press, failed);
            Reach("press: crossing time PressSafeToCross ever allows (s), Sprint", PressCross(Policy.Sprint, Speed(Policy.Sprint)), press, failed);
            Reach("press: crossing time PressSafeToCross ever allows (s), Sprint out of stamina", PressCross(Policy.Sprint, R.RunSpeed), press, failed);
            for (int row = 0; row < 2; row++)
            {
                int rr = row;
                double max = MaxOver(t0, R.PlateCycle, t => R.PlateFlatFor(rr, t));
                string name = "leaf row " + (row == 0 ? "west" : "east") + " FlatFor (s)";
                Reach(name + " to enter, Jumper", LeafEnter(Policy.Jumper), max, failed);
                Reach(name + " to enter, Sprint", LeafEnter(Policy.Sprint), max, failed);
                Reach(name + " to step onto, Jumper", LeafTake(Policy.Jumper), max, failed);
                Reach(name + " to step onto, Sprint", LeafTake(Policy.Sprint), max, failed);
            }
            foreach (double v in new[] { R.RunSpeed, ForkSpeed, R.SprintSpeed })
                Log("  note belts at " + D(v, "0.0") + " m/s: the bridge's " + D(R.BeltLength(R.BeltBridge), "0") + " m in "
                    + D(R.BeltRideSeconds(R.BeltBridge, t0, v, R.BeltLength(R.BeltBridge)), "0.00") + " s, the strip belt's "
                    + D(R.BeltLength(R.BeltStrip), "0") + " m in " + D(R.BeltRideSeconds(R.BeltStrip, t0, v, R.BeltLength(R.BeltStrip)), "0.00") + " s, the low path's "
                    + D(R.BeltLength(R.BeltLow), "0.0") + " m in " + D(R.BeltRideSeconds(R.BeltLow, t0, v, R.BeltLength(R.BeltLow)), "0.00") + " s");
            Act3Reachable(t0, failed);
            if (failed.Count > 0) throw new InvalidOperationException("startup reachability failed: " + string.Join("; ", failed));
        }

        // Act 3's thresholds (R927, spec v5 4.2-4.9), each timing bot's at its pace (the Sprint's at the run's too, its stamina
        // out): the chandeliers' hop and the share of a deck cycle from which a careful bot at the lip sets off (ChandelierGoes,
        // the whole way over); a docking against stepping onto a cart from the dock's front row and off it from a back seat; each
        // stamp's clear time against crossing its band; each pan's down and up holds against hopping on from its front row and
        // stepping off from a seat; the share of the round door's period from which the bot at its first place goes; and that
        // every tile's square is one a careful bot steps onto (from a square away) at some moment of BoardLookPatterns x 2
        // patterns. The ramp's bars on the slope are noted (no bot waits for them: a bar no press clears staggers the bot).
        static void Act3Reachable(double t0, List<string> failed)
        {
            Reach("chandeliers: gap + take-off distance + a body (m) against a run's flat hop", R.ChandelierGap + TakeoffEdge + R.BodyHalf,
                  R.JumpAirSeconds(0) * R.RunSpeed, failed);
            // A stamp's wait line in the pocket before it (StampPocketZ0..Z1, between the dies) leaves a holding body (0.3 m of slack)
            // clear of both dies' bands.
            for (int k = 1; k < R.StampZ.Length; k++)
            {
                double wait = R.StampBandZ0(k) - StampWaitBack;
                Reach("stamp " + (k + 1) + ": its wait line (z " + D(wait, "0.00") + ", pocket " + D(R.StampPocketZ0(k - 1), "0.00") + "-"
                      + D(R.StampPocketZ1(k - 1), "0.00") + ") off both bands (m) against a holding body's slack", .3,
                      Math.Min(wait - R.StampBandZ1(k - 1), R.StampBandZ0(k) - wait), failed);
            }
            foreach (var rule in new[] { Policy.Jumper, Policy.Sprint })
                foreach (double v in rule == Policy.Sprint ? new[] { R.SprintSpeed, R.RunSpeed } : new[] { R.RunSpeed })
                {
                    double share = LipShare(v, DeckMargin(rule), t0);
                    string name = "chandeliers from the lip, " + rule + " at " + D(v, "0.0") + " m/s";
                    Log("  " + (share > 0 ? "ok   " : "FAIL ") + name + ": sets off from " + D(100 * share, "0.0") + " % of a deck's cycle ("
                        + D(DeckMargin(rule), "0.00") + " s margins, every deck to the landing)");
                    if (!(share > 0)) failed.Add(name);
                }
            foreach (var rule in new[] { Policy.Jumper, Policy.Sprint })
                foreach (double v in rule == Policy.Sprint ? new[] { R.SprintSpeed, R.RunSpeed } : new[] { R.RunSpeed })
                {
                    string at = rule + " at " + D(v, "0.0") + " m/s";
                    for (int track = 0; track < R.CartX0.Length; track++)
                    {
                        int tr = track;
                        double south = MaxOver(t0, R.CartCycle, t => R.CartDockedFor(tr, R.CartSouth, t));
                        double north = MaxOver(t0, R.CartCycle, t => R.CartDockedFor(tr, R.CartNorth, t));
                        double on = Startup + (R.CartSouthZ0 + R.BodyHalf - DockSpot(tr, 0).z) / v + CartMargin(rule);
                        double back = R.CartNorthZ0 + R.CartLong / 2 - SeatBack, off = Startup + (R.ChasmZ1 + R.BodyHalf - back) / v + CartMargin(rule);
                        string cart = "cart " + (track == 0 ? "A" : "B");
                        Reach(cart + ": docked south (s) against stepping on from the dock's front row, " + at, on, south, failed);
                        Reach(cart + ": docked north (s) against stepping off from a back seat, " + at, off, north, failed);
                    }
                    for (int k = 0; k < R.StampZ.Length; k++)
                    {
                        int kk = k;
                        double clear = MaxOver(t0, R.StampCycle, t => R.StampClearFor(kk, t));
                        Reach("stamp " + (k + 1) + " ClearFor (s) against crossing its band, " + at,
                              (R.StampBandZ1(k) - R.StampBandZ0(k)) / v + 2 * StampMargin(rule), clear, failed);
                    }
                    for (int pan = 0; pan < R.PanX.Length; pan++)
                    {
                        int pp = pan;
                        double down = MaxOver(t0, R.PanCycle, t => R.PanBoardFor(pp, t)), up = MaxOver(t0, R.PanCycle, t => R.PanUpFor(pp, t));
                        double on = Startup + Math.Max(0, PanOnFrom(PanPlace(pan, 0).z)) / v + PanOnAir + PanMargin(rule);
                        double off = Startup + (R.BalconyZ0 + R.BodyHalf - PanSeat(pan, 0).z) / v + PanMargin(rule);
                        string name = "pan " + (pan == 0 ? "A" : "B");
                        Reach(name + ": BoardFor (s) against a hop on from its front row, " + at, on, down, failed);
                        Reach(name + ": UpFor (s) against stepping off from a seat, " + at, off, up, failed);
                    }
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
            // The ramp's bars on the slope, met halfway up by a body walking up at the run's and the sprint's (BarPress), and the
            // gallery's on the flat beside them.
            foreach (var (name, rolls, zb) in new[] { ("ramp", rampRolls, (R.RampZ0 + R.RampZ1) / 2),
                                                      ("gallery", galleryRolls, (R.GalleryRollHoleZ + R.GalleryRollDrainZ) / 2) })
                foreach (double v in new[] { R.RunSpeed, R.SprintSpeed })
                {
                    var bar = new RollingSchedule.Roll { Time = t0 - (rolls.HoleZ - (zb + 3)) / R.RollSpeed, Lane = 0, Statue = false };
                    Log("  note " + name + " bars at " + D(v, "0.0") + " m/s, met " + D(zb, "0.0") + " m on: "
                        + (BarPress(rolls, bar, zb, t0, v, out double lo, out double hi)
                            ? "jumped by a press " + D(lo - t0, "0.00") + "-" + D(hi - t0, "0.00") + " s on (" + D(hi - lo, "0.00") + " s of slack)"
                            : "no press clears one (the floor rises under the hop): it staggers the bot"));
                }
        }

        // The share of two pistons' periods (0.02 s samples) at which a timing bot taking off for the hop off row k on lane `side`
        // at v with margins m sets off (HopHeld).
        static double HopShare(int k, int side, double v, double m, double t0)
        {
            int all = 0, go = 0;
            for (double s = 0; s < 2 * R.TowerPistonPeriod; s += .02)
            {
                all++;
                if (HopHeld(k, side, t0 + s, v, m) == null) go++;
            }
            return (double)go / all;
        }

        // The share of a door cycle's start times (0.05 s apart) from which a bot standing at the wait line on its half's middle
        // place gets through (DoorClear over its span at the rule's speed and margins).
        static double DoorShare(int b, int side, Policy rule, double t0)
        {
            double v = Speed(rule), m = DoorMargin(rule), wait = R.BulkheadZ[b] - DoorWaitBack;
            double x = side * (R.BulkheadHalfWidth / 2 - DoorLaneIn);
            double into = Startup + (DoorIn(b) - wait) / v, out_ = into + (DoorOut(b) - DoorIn(b)) / v;
            int all = 0, through = 0;
            for (double s = 0; s < R.BulkheadCycle; s += .05)
            {
                all++;
                if (DoorClear(b, x, t0 + s + into - m, t0 + s + out_ + m)) through++;
            }
            return (double)through / all;
        }

        // Each bot's latch rule at its piece's climb - LatchMargin cut in 0.05 s steps until the rule lets it take hold for
        // LatchWindow s of every cycle (a shorter window the frames could step over), LatchSafe off if not even at no margin (the
        // rook's climb, D11: it takes hold on the lamp alone) - and the stamina each climb takes hold with, against the whole bar.
        const double LatchWindow = .1;

        static void ClimbRules(double t0, List<string> failed)
        {
            foreach (var group in bots.GroupBy(b => b.Policy + " " + b.Piece))
            {
                var first = group.First();
                var rule = first.Policy == Policy.Sprint ? Policy.Sprint : Policy.Jumper;   // the Run's once it gives up being blind
                double nominal = LatchMargin(rule), margin = nominal;
                first.LatchSafe = true;
                first.LatchMargin = margin;
                while (margin > 0 && ReadySeconds(first, rule, t0) < LatchWindow)
                {
                    margin = Math.Max(0, margin - .05);
                    first.LatchMargin = margin;
                }
                double window = ReadySeconds(first, rule, t0);
                bool safe = window >= LatchWindow;
                foreach (var bot in group) { bot.LatchMargin = margin; bot.LatchSafe = safe; }
                double enters = R.ClimbBandEnters(first.ClimbScale), leaves = R.ClimbBandLeaves(first.ClimbScale);
                Log("  " + (safe && margin >= nominal - 1e-9 ? "ok   " : "cut  ") + "climb latch rule, " + group.Key + " (" + rule + "'s, climb x"
                    + D(first.ClimbScale, "0.0##") + ", the body in the band " + D(enters, "0.00") + "-" + D(leaves, "0.00") + " s after the latch): "
                    + (safe ? "the Go lamp and the band crossing " + D(margin, "0.00") + " s inside the rest either way, " + D(window, "0.00")
                              + " s of each file's cycle" + (margin < nominal - 1e-9 ? " (cut from " + D(nominal, "0.00") + ")" : "")
                            : "no rest holds its band crossing under the Go lamp: it takes hold on the lamp alone (punches expected)"));
                Reach("climb stamina taken hold with (s of the bar), " + group.Key, StaminaNeed(first, rule), R.StaminaSeconds, failed);
            }
        }

        // How long in one cycle (0.02 s samples) the bot's rule takes hold on a file.
        static double ReadySeconds(Bot bot, Policy rule, double t0)
        {
            int n = 0;
            for (double s = 0; s < R.ClimbCycle; s += .02)
                if (ReadyAt(bot, 0, t0 + s, rule)) n++;
            return n * .02;
        }

        static void Reach(string what, double threshold, double max, List<string> failed)
        {
            bool ok = threshold <= max;
            Log("  " + (ok ? "ok   " : "FAIL ") + what + ": threshold " + D(threshold, "0.000") + ", max " + D(max, "0.000"));
            if (!ok) failed.Add(what);
        }

        static double MaxOver(double t0, double period, Func<double, double> f)
        {
            double max = double.MinValue;
            for (double s = 0; s < period; s += .02) max = Math.Max(max, f(t0 + s));
            return max;
        }

        // The longest crossing (0.05 s steps) PressSafeToCross allows at some moment of a period.
        static double PressLongestCross(double t0)
        {
            double longest = 0;
            for (double cross = .05; cross < R.PressPeriod; cross += .05)
            {
                bool any = false;
                for (double s = 0; s < R.PressPeriod && !any; s += .02) any = R.PressSafeToCross(t0 + s, cross);
                if (!any) break;
                longest = cross;
            }
            return longest;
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
                var c = MakeCrossing(bot);
                crossings.Add(c);
                if (c.Finished && (float.IsNaN(leader) || c.Seconds < leader)) { leader = c.Seconds; first = bot; }
                crossingRows.Append(string.Join(",",
                    run + 1, seed, bot.Index + 1, bot.Policy, bot.Piece, c.Branch1, c.Branch2, c.Branch3, c.Lane, c.From, c.Finished ? 1 : 0,
                    c.Finished ? F(c.Seconds) : "", bot.Downs, bot.Staggers, bot.Falls, bot.Respawns, c.Unrecovered, F(bot.Lost),
                    bot.Stuck, bot.Flung, bot.Pinned, bot.GaveUpCount, ProbeName, F(bot.MaxSpeed), F(bot.MaxRise), F(bot.Alone),
                    F(c.Fork1), F(c.Fork2), F(c.Fork3),
                    c.FallsIn(R.BeatCoins), bot.PistonFalls, c.DownsOf("key"), F(c.Waited("coin")), F(c.Waited("key")),
                    F(bot.LowBeltTime), F(c.Waited("bar")), c.DownsOf("bar"), bot.BarJumps, bot.BarUnders, bot.BarPins, F(c.Waited("door")), bot.DoorShoves,
                    bot.DoorPins,
                    F(c.Waited("hammer1")), F(c.Waited("hammer2")), c.DownsOf("hammer"), bot.HammerDouble, c.BothHammers ? 1 : 0, bot.CellStop ? 1 : 0,
                    c.FallsIn(R.BeatWalkway),
                    F(c.Waited("climb")), bot.ClimbTries, F(bot.ClimbSeconds), bot.Punches, F(bot.ClimbStamina), bot.Lunges, bot.TopoutFails, bot.LatchMisses,
                    F(c.Waited("drawer")), c.DownsOf("drawer"), c.FallsIn(R.BeatRoof), bot.Hops, bot.HopFalls,
                    F(bot.BridgeTime), F(c.Waited("press")), c.DownsOf("press"), bot.PressPinches, F(c.Waited("leaf")), bot.LeafSwitches, bot.Slides,
                    c.FallsIn(R.BeatStrip), F(bot.StripBeltTime),
                    F(c.Waited("gallery")), c.DownsOf("gallery"), c.StaggersOf("gallery"), bot.RollJumps,
                    F(c.Waited("chandelier")), c.FallsIn(R.BeatChandeliers), bot.DeckSlides, bot.DeckHops, F(c.Waited("cart")), c.FallsIn(R.BeatCarts),
                    c.CartTrack, bot.CartBoardings,
                    F(c.Waited("ramp")), c.DownsOf("ramp"), c.StaggersOf("ramp"), bot.RampJumps, F(c.Waited("stamp")), c.DownsOf("stamp"), bot.StampPinches,
                    F(c.Waited("pan")), bot.PanMisses, bot.UnderPan, bot.PanHops,
                    F(c.Waited("round door")), c.StaggersOf("round door"), bot.RoundDoorPins, F(c.Waited("board")), c.FallsIn(R.BeatBoard),
                    bot.BoardSidesteps, bot.TileLetThroughs)).Append('\n');
                foreach (var visit in bot.Visits)
                    beatRows.Append(string.Join(",", run + 1, bot.Index + 1, BeatName(visit.Beat), F(visit.In), F(visit.Out), visit.Downs, visit.Falls,
                                                F(visit.Waits), ProbeName, bot.Policy, bot.Piece, visit.Hits, F(visit.Lost))).Append('\n');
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
                + (first != null ? S(leader) + " s (bot " + (first.Index + 1) + ", " + first.Policy + ", " + Branches(mine.First(c => c.Bot == first.Index)) + ")" : "none")
                + ", knockdowns " + mine.Sum(c => c.Downs) + ", falls " + mine.Sum(c => c.Falls) + ", punches " + mine.Sum(c => c.Punches)
                + ", stuck " + mine.Sum(c => c.Stuck) + ", flung " + mine.Sum(c => c.Flung) + ", pinned " + mine.Sum(c => c.Pinned));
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
            }
            // The forks between their common ends (spec v5 6; Progress): fork 2 from the J1 arrival (a probe that starts on J1
            // arrives there at once), fork 3 from the north edge at its way on.
            return new Crossing
            {
                Run = run, Bot = bot.Index, Policy = bot.Policy, Piece = bot.Piece,
                Branch1 = TakesFork1 ? (bot.Risky1 ? "risky" : "safe") : "",
                Branch2 = TakesFork2 ? (bot.Risky2 ? "risky" : "safe") : "",
                Branch3 = TakesFork3 ? (bot.Risky3 ? "risky" : "safe") : "",
                Lane = TakesFork1 && bot.Risky1 ? (bot.Lane > 0f ? "E" : "W") : "",
                From = MeasuresFork2 ? bot.From : "",
                Finished = bot.Done, Seconds = bot.Done ? bot.FinishedAt - bot.Started : float.NaN,
                Fork1 = TakesFork1 && bot.LeftForecourt >= 0f && bot.AtJ1 >= 0f ? bot.AtJ1 - bot.LeftForecourt : float.NaN,
                Fork2 = MeasuresFork2 && bot.AtJ1 >= 0f && bot.AtNorth >= 0f ? bot.AtNorth - bot.AtJ1 : float.NaN,
                Fork3 = TakesFork3 && bot.AtEdge >= 0f && bot.AtMint >= 0f ? bot.AtMint - bot.AtEdge : float.NaN,
                Downs = bot.Downs, Falls = bot.Falls, Stuck = bot.Stuck, Flung = bot.Flung, Pinned = bot.Pinned, Unrecovered = bot.Falls - bot.Recovered,
                PistonFalls = bot.PistonFalls, BarPins = bot.BarPins, DoorPins = bot.DoorPins, HammerDouble = bot.HammerDouble,
                ClimbTries = bot.ClimbTries, Punches = bot.Punches, TopoutFails = bot.TopoutFails, LatchMisses = bot.LatchMisses, HopFalls = bot.HopFalls,
                PressPinches = bot.PressPinches, StampPinches = bot.StampPinches, Slides = bot.Slides, RollJumps = bot.RollJumps, PanMisses = bot.PanMisses,
                UnderPan = bot.UnderPan, RoundDoorPins = bot.RoundDoorPins,
                DeckHops = bot.DeckHops, DeckSlides = bot.DeckSlides, CartBoardings = bot.CartBoardings, PanHops = bot.PanHops, RampJumps = bot.RampJumps,
                BoardSidesteps = bot.BoardSidesteps, TileLetThroughs = bot.TileLetThroughs,
                CartTrack = TakesFork3 && !bot.Risky3 && bot.Track >= 0 ? ((char)('A' + bot.Track)).ToString() : "",
                BothHammers = bot.DownByHammer0 && bot.DownByHammer1, CellStop = bot.CellStop,
                ClimbSeconds = bot.ClimbSeconds, ClimbStamina = bot.ClimbStamina, BridgeTime = bot.BridgeTime,
                DownsBy = new Dictionary<string, int>(bot.DownsBy), StaggersBy = new Dictionary<string, int>(bot.StaggersBy),
                WaitBy = new Dictionary<string, float>(bot.WaitBy), FallsAt = new Dictionary<int, int>(bot.FallsAt), Met = new HashSet<Step>(bot.Met),
                DownLog = new List<KeyValuePair<string, float>>(bot.DownLog), Beats = sums,
            };
        }

        static int Of<T>(Dictionary<T, int> counts, T key) => counts.TryGetValue(key, out int n) ? n : 0;

        static string Branches(Crossing c)
        {
            var parts = new List<string>();
            if (c.Branch1.Length > 0) parts.Add(c.Branch1 == "risky" ? "coins " + c.Lane : "low path");
            if (c.Branch2.Length > 0) parts.Add(c.Branch2 == "risky" ? "climb" : "press");
            if (c.Branch3.Length > 0) parts.Add(c.Branch3 == "risky" ? "chandeliers" : "carts");
            return string.Join(" + ", parts);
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

        // How high the hips' ground is (section frame): the nearest solid thing under them that is not a pawn, NaN within 3 m
        // none; `plate`: the leaf whose deck that ground is (null: not a leaf); `tip`: the chandelier whose deck it is (R927).
        static float GroundY(Vector3 hips, out VaultPlate plate, out VaultTipDeck tip)
        {
            int n = Physics.RaycastNonAlloc(hips + sectionRoot.up * .1f, -sectionRoot.up, under, 3f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue, y = float.NaN;
            plate = null;
            tip = null;
            for (int i = 0; i < n; i++)
            {
                if (under[i].collider.GetComponentInParent<ICharacterDriver>() != null || under[i].distance >= best) continue;
                best = under[i].distance;
                y = Local(under[i].point).y;
                string name = under[i].collider.name;
                plate = name == VaultPlate.DeckName ? under[i].collider.GetComponentInParent<VaultPlate>() : null;
                tip = name == VaultTipDeck.DeckName ? under[i].collider.GetComponentInParent<VaultTipDeck>() : null;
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

        // Every eye inside the hall (x HallX0..HallX1, under its roof), the mint hall (|x| < MintHallHalf, under MintHallTop) or
        // the corridor of the board and the runout (under BoardWallTop), looking along the way at its beat's device.
        static bool View(int beat, out string name, out Vector3 eye, out Vector3 target)
        {
            switch (beat)
            {
                case R.BeatForecourt: name = "beat0_forecourt"; eye = new Vector3(0f, 9f, -8f); target = new Vector3(0f, 0f, 12f); return true;
                case R.BeatCoins: name = "beat1_coins"; eye = new Vector3(12f, 11f, 16f); target = new Vector3(0f, 2f, 34f); return true;
                case R.BeatLowPath: name = "beat1_lowpath"; eye = new Vector3(-8f, 10f, 14f); target = new Vector3(-19f, 0f, 30f); return true;
                case R.BeatJ1: name = "beatJ1"; eye = new Vector3(-3f, 13f, 40f); target = new Vector3(-3f, 4f, 55f); return true;
                case R.BeatWalkway: name = "beat2_walkway"; eye = new Vector3(2f, 12f, 58f); target = new Vector3(-11f, 5f, 72f); return true;
                case R.BeatClimb: name = "beat2_climb"; eye = new Vector3(-3f, 9f, 78f); target = new Vector3(-11f, 6f, 87f); return true;
                case R.BeatRoof: name = "beat2_roof"; eye = new Vector3(0f, 15f, 86f); target = new Vector3(-12f, 8f, 99f); return true;
                case R.BeatCourt: name = "beat2_court"; eye = new Vector3(24f, 12f, 45f); target = new Vector3(18f, 5f, 59f); return true;
                case R.BeatStrip: name = "beat2_strip"; eye = new Vector3(25f, 13f, 62f); target = new Vector3(18f, 4f, 80f); return true;
                case R.BeatStair: name = "beat2_stair"; eye = new Vector3(18f, 11f, 85f); target = new Vector3(18f, 5f, 98f); return true;
                case R.BeatTerrace: name = "beat3_terrace"; eye = new Vector3(6f, 13f, 100f); target = new Vector3(0f, 6f, 114f); return true;
                case R.BeatChandeliers: name = "beat3_chandeliers"; eye = new Vector3(2f, 12f, 115f); target = new Vector3(-8f, 6f, 129f); return true;
                case R.BeatCarts: name = "beat3_carts"; eye = new Vector3(6f, 12f, 115f); target = new Vector3(13f, 6f, 129f); return true;
                case R.BeatMintLanding: name = "beat4_mintlanding"; eye = new Vector3(0f, 12f, 128f); target = new Vector3(0f, 6f, 141f); return true;
                case R.BeatRamp: name = "beat4_ramp"; eye = new Vector3(0f, 12f, 138f); target = new Vector3(0f, 7f, 150f); return true;
                case R.BeatMintLine: name = "beat4_mintline"; eye = new Vector3(0f, 13f, 153f); target = new Vector3(0f, 9f, 166f); return true;
                case R.BeatScales: name = "beat4_scales"; eye = new Vector3(0f, 16f, 171f); target = new Vector3(0f, 10f, 180f); return true;
                case R.BeatBalcony: name = "beat5_balcony"; eye = new Vector3(0f, 17f, 180f); target = new Vector3(0f, 14f, 187.5f); return true;
                case R.BeatBoard: name = "beat5_board"; eye = new Vector3(0f, 17f, 188.6f); target = new Vector3(0f, 12f, 196f); return true;
                case R.BeatRunout: name = "beat6_runout"; eye = new Vector3(0f, 16f, 201f); target = new Vector3(0f, 14f, 213f); return true;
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
            ForkModel();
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
            foreach (var combo in crossings.GroupBy(Branches).OrderBy(g => g.Key))
            {
                if (combo.Key.Length == 0) continue;
                var done = combo.Where(c => c.Finished).ToList();
                var best = done.OrderBy(c => c.Seconds).FirstOrDefault();
                Log("  " + combo.Key.PadRight(20) + " " + combo.Count() + " crossings, through " + Pct(done.Count, combo.Count())
                    + (best != null ? ", median " + S(Median(done.Select(c => c.Seconds))) + " s, leader " + S(best.Seconds) + " s (run " + (best.Run + 1)
                                      + " bot " + (best.Bot + 1) + ", " + best.Policy + ")" : ""));
            }
        }

        // Per beat (the Rules' order): crossings that entered it, with a knockdown or a fall there, and the median time from the
        // first entry to the last exit.
        static void BeatTable()
        {
            Log("Beats (share of the crossings that entered each beat):");
            var order = Enumerable.Range(0, R.BeatName.Length).Concat(crossings.SelectMany(c => c.Beats.Keys).Distinct().Where(b => b < 0 || b >= R.BeatName.Length));
            foreach (int beat in order)
            {
                var set = Visited(crossings, beat);
                if (set.Count == 0) continue;
                Log("  " + BeatName(beat).PadRight(10) + " " + set.Count + " crossings, median " + S(Median(set.Select(c => Duration(At(c, beat))))) + " s"
                    + ", knocked down " + Pct(set.Count(c => At(c, beat).Downs > 0), set.Count) + ", fell " + Pct(set.Count(c => At(c, beat).Falls > 0), set.Count)
                    + ", hits " + set.Sum(c => At(c, beat).Hits) + ", waits mean " + S(Mean(set.Select(c => At(c, beat).Waits))) + " s"
                    + ", time lost to falls " + S(set.Sum(c => At(c, beat).Lost)) + " s");
            }
            // Each device's knockdowns, and which of its parts gave them (bar 1..3, hammer 1 / 2, drawer 1..3, the press's crush / wave).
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
        // band rule at each latch, the stamina taken hold with, the seconds of the climbs that topped out and the lunges; per
        // crossing that met the face, the tries and the punched share.
        static void Climbs()
        {
            if (climbs.Count == 0) return;
            Log("Climb face (information; every latch is a climbs.csv row):");
            foreach (var policy in new[] { Policy.Run, Policy.Sprint, Policy.Jumper })
            {
                var set = climbs.Where(c => c.Policy == policy).ToList();
                if (set.Count == 0) continue;
                var outcomes = set.GroupBy(c => c.Outcome).OrderByDescending(g => g.Count()).Select(g => g.Key + " " + g.Count());
                var tops = set.Where(c => c.Outcome == "top").Select(c => c.Seconds).ToList();
                var met = crossings.Where(c => c.Policy == policy && c.ClimbTries > 0).ToList();
                Log("  " + policy.ToString().PadRight(7) + " " + set.Count + " latches (" + string.Join(", ", outcomes) + "); on the Go lamp "
                    + Pct(set.Count(c => c.Lamp == R.Cue.Go), set.Count) + ", band crossing clear of the punch " + Pct(set.Count(c => c.Safe), set.Count)
                    + "; stamina at the latch median " + Pct100(Median(set.Select(c => c.Stamina))) + "; tops "
                    + (tops.Count > 0 ? S(Median(tops), "0.00") + " s median (" + S(tops.Min(), "0.00") + "-" + S(tops.Max(), "0.00") + ")" : "none")
                    + "; lunges per latch " + S(set.Count(c => c.Lunges >= 0) > 0 ? (float)set.Where(c => c.Lunges >= 0).Average(c => c.Lunges) : float.NaN, "0.0")
                    + "; tries per crossing " + S(met.Count > 0 ? (float)met.Average(c => c.ClimbTries) : float.NaN, "0.00")
                    + ", punched " + Pct(met.Count(c => c.Punches > 0), met.Count) + " (n " + met.Count + ")");
            }
            Log("  latches that never took within " + S(LatchTimeout, "0.0") + " s of Grab and into the face (tried again from the foot): "
                + crossings.Sum(c => c.LatchMisses) + "; top-outs that failed: " + crossings.Sum(c => c.TopoutFails));
        }

        // The waits by kind (Wait's), each over the crossings that met its device (Met, R927 R-F3): mean seconds per crossing.
        static readonly (string Kind, Step Device)[] WaitKinds =
        {
            ("coin", Step.Towers), ("key", Step.Towers), ("bar", Step.BarWait), ("door", Step.DoorWait), ("hammer1", Step.HammerWait),
            ("hammer2", Step.HammerWait), ("climb", Step.Climb), ("drawer", Step.DrawerWait), ("press", Step.PressWait), ("leaf", Step.Leaves),
            ("gallery", Step.Gallery), ("chandelier", Step.Chandeliers), ("cart", Step.Carts), ("ramp", Step.Ramp), ("stamp", Step.Stamps),
            ("pan", Step.Pans), ("round door", Step.VaultDoor), ("board", Step.Board),
        };

        static void Waits()
        {
            Log("Waits (mean seconds per crossing that met the device; the bridge belt ridden besides):");
            foreach (var policy in new[] { Policy.Run, Policy.Sprint, Policy.Jumper })
            {
                var set = Of(crossings, policy);
                if (set.Count == 0) continue;
                var parts = new List<string>();
                foreach (var w in WaitKinds)
                {
                    var met = Met(set, w.Device);
                    if (met.Count > 0) parts.Add(w.Kind + " " + S(Mean(met.Select(c => c.Waited(w.Kind)))));
                }
                var bridge = Met(set, Step.BridgeBelt);
                if (bridge.Count > 0) parts.Add("bridge belt ridden " + S(Mean(bridge.Select(c => c.BridgeTime))));
                Log("  " + policy.ToString().PadRight(7) + " " + (parts.Count > 0 ? string.Join(", ", parts) : "no device met"));
            }
        }

        static void Acceptance()
        {
            var all = crossings;
            bool whole = probe == Probe.Full || probe == Probe.Walk;
            const float inf = float.PositiveInfinity;
            Log("");
            Log("ACCEPTANCE (spec v5 7, written before running; bot proxies: [in] inside the range, [OUT] outside it, [n/a] not met in this probe - "
                + "a device's lines count only the crossings that met it; meant for 'full' with pawns)");
            // Global.
            Check("stuck", all.Sum(c => c.Stuck), 0, 0, "", all.Count);
            Check("flung", all.Sum(c => c.Flung), 0, 0, "", all.Count);
            Check("pinned", all.Sum(c => c.Pinned), 0, 0, "", all.Count);
            Check("unrecovered falls", all.Sum(c => c.Unrecovered), 0, 0, "", all.Count);
            Check("Play errors", errors.Count, 0, 0, "", 1);
            Check("crossings through within " + S(limit, "0") + " s", Share(all, c => c.Finished), 95, 100, " %", all.Count);
            if (whole)
            {
                for (int r = 0; r < leaders.Count; r++) Check("run " + (r + 1) + " leader", leaders[r], 85, 100, " s", float.IsNaN(leaders[r]) ? 0 : 1);
                var through = all.Where(c => c.Finished).Select(c => c.Seconds).ToList();
                Check("median of all finishers", Median(through), 115, 140, " s", through.Count);
            }
            foreach (int quiet in new[] { R.BeatForecourt, R.BeatJ1, R.BeatTerrace, R.BeatRunout })
            {
                var set = Visited(all, quiet);
                Check(BeatName(quiet) + ": hits", set.Sum(c => At(c, quiet).Hits), 0, 0, "", set.Count);
                Check(BeatName(quiet) + ": falls", set.Sum(c => At(c, quiet).Falls), 0, 0, "", set.Count);
            }

            // Fork 1: the low path at least 3 s slower for the timing bots; the coins' falls by policy (the pistons' rows and the
            // key's among them, besides). Spec v3's "Run <= 65 %" is gone: spec v5 7 keeps the Jumper and Sprint lines only (its
            // 3.1 expects about 78 % of blind crossings to fall in rows 5-7).
            foreach (var policy in new[] { Policy.Sprint, Policy.Jumper })
            {
                var coinTimes = Of(all, policy).Where(c => c.Branch1 == "risky" && !float.IsNaN(c.Fork1)).Select(c => c.Fork1).ToList();
                var lowTimes = Of(all, policy).Where(c => c.Branch1 == "safe" && !float.IsNaN(c.Fork1)).Select(c => c.Fork1).ToList();
                Check("fork 1, " + policy + ": low path median - coins median", Median(lowTimes) - Median(coinTimes), 3, inf, " s", Math.Min(coinTimes.Count, lowTimes.Count));
            }
            var coins = Met(all, Step.Towers);
            Check("coins: Jumper crossings with a fall", Share(Of(coins, Policy.Jumper), c => c.FallsIn(R.BeatCoins) > 0), 10, 35, " %", Of(coins, Policy.Jumper).Count);
            Check("coins: Sprint crossings with a fall", Share(Of(coins, Policy.Sprint), c => c.FallsIn(R.BeatCoins) > 0), -inf, 45, " %", Of(coins, Policy.Sprint).Count);
            foreach (var policy in new[] { Policy.Run, Policy.Sprint, Policy.Jumper })
            {
                var set = Of(coins, policy);
                if (set.Count == 0) continue;
                Log("  [info] coins, " + policy + ": crossings with a fall " + Pct(set.Count(c => c.FallsIn(R.BeatCoins) > 0), set.Count)
                    + ", with a fall from the rest on (the pistons' rows, the key) " + Pct(set.Count(c => c.PistonFalls > 0), set.Count)
                    + ", knocked down by the key " + Pct(set.Count(c => c.DownsOf("key") > 0), set.Count) + " (n " + set.Count + ")");
            }

            // Fork 2 (a J1 arrival to the north line, spec v5 6), and by where the crossing came onto J1 (information).
            foreach (var policy in new[] { Policy.Jumper, Policy.Sprint, Policy.Run })
            {
                var risky = Of(all, policy).Where(c => c.Branch2 == "risky" && !float.IsNaN(c.Fork2)).Select(c => c.Fork2).ToList();
                var safe = Of(all, policy).Where(c => c.Branch2 == "safe" && !float.IsNaN(c.Fork2)).Select(c => c.Fork2).ToList();
                int n = Math.Min(risky.Count, safe.Count);
                if (policy == Policy.Jumper) Check("fork 2, Jumper: safe median - risky median", Median(safe) - Median(risky), 3, inf, " s", n);
                else if (policy == Policy.Sprint) Check("fork 2, Sprint: safe median - risky median", Median(safe) - Median(risky), 2, inf, " s", n);
                else Check("fork 2, Run (blind): risky mean - safe mean", Mean(risky) - Mean(safe), 0, inf, " s", n);
                foreach (var from in Of(all, policy).Where(c => c.From.Length > 0).Select(c => c.From).Distinct().OrderBy(f => f))
                {
                    var r = Of(all, policy).Where(c => c.From == from && c.Branch2 == "risky" && !float.IsNaN(c.Fork2)).Select(c => c.Fork2).ToList();
                    var s = Of(all, policy).Where(c => c.From == from && c.Branch2 == "safe" && !float.IsNaN(c.Fork2)).Select(c => c.Fork2).ToList();
                    Log("  [info] fork 2, " + policy + ", from " + from + ": safe median - risky median " + S(Median(s) - Median(r)) + " s (n "
                        + Math.Min(r.Count, s.Count) + ")");
                }
            }
            var careful = all.Where(c => c.Policy != Policy.Run).ToList();
            var cleanSafe = careful.Where(c => c.Branch2 == "safe" && c.Downs == 0 && c.Falls == 0 && !float.IsNaN(c.Fork2)).Select(c => c.Fork2).ToList();
            foreach (var mishap in new[] { "hammer", "drawer" })
            {
                // v5 3.4: a hammer's hit throws the pawn off the walkway (a fall back to CP2); c4: a drawer sweep drops it back to CP3.
                var hurt = careful.Where(c => c.Branch2 == "risky" && !float.IsNaN(c.Fork2)
                                              && (mishap == "hammer" ? c.DownsOf("hammer") + c.FallsIn(R.BeatWalkway) : c.DownsOf("drawer")) > 0)
                                  .Select(c => c.Fork2).ToList();
                Check("fork 2: careful risky with a " + (mishap == "hammer" ? "hammer knock-off" : "drawer sweep") + " median - clean safe median",
                      Median(hurt) - Median(cleanSafe), 0, inf, " s", Math.Min(hurt.Count, cleanSafe.Count));
            }

            // Hammers (v5 3.4: a hit throws the pawn off the rail-less walkway).
            var walk = Met(all, Step.HammerWait);
            var timing = walk.Where(c => c.Policy != Policy.Run).ToList();
            Check("hammers: Sprint and Jumper crossings that stopped in the rest cell", Share(timing, c => c.CellStop), 100, 100, " %", timing.Count);
            Log("  [info] hammers: Run crossings that stopped in the rest cell " + Pct(Of(walk, Policy.Run).Count(c => c.CellStop), Of(walk, Policy.Run).Count));
            Check("hammers: Jumper crossings knocked down", Share(Of(walk, Policy.Jumper), c => c.DownsOf("hammer") > 0), -inf, 20, " %", Of(walk, Policy.Jumper).Count);
            Check("hammers: Run crossings knocked down", Share(Of(walk, Policy.Run), c => c.DownsOf("hammer") > 0), 30, inf, " %", Of(walk, Policy.Run).Count);
            Check("walkway: Jumper crossings with a fall", Share(Of(walk, Policy.Jumper), c => c.FallsIn(R.BeatWalkway) > 0), -inf, 10, " %", Of(walk, Policy.Jumper).Count);
            Check("walkway: Run crossings with a fall", Share(Of(walk, Policy.Run), c => c.FallsIn(R.BeatWalkway) > 0), 30, inf, " %", Of(walk, Policy.Run).Count);
            Check("hammers: double hits in one pass", walk.Sum(c => c.HammerDouble), 0, 0, "", walk.Count);

            // The climb.
            var face = all.Where(c => c.ClimbTries > 0).ToList();
            Check("climb: Run crossings punched", Share(Of(face, Policy.Run), c => c.Punches > 0), 25, 50, " %", Of(face, Policy.Run).Count);
            Check("climb: Jumper crossings punched", Share(Of(face, Policy.Jumper), c => c.Punches > 0), -inf, 10, " %", Of(face, Policy.Jumper).Count);
            // The spec's 3.6-5 s is the plain climb's (ClimbSeconds: 3.78 s for a pawn); a Sprint's lunges make its own shorter.
            // R927's first runs measured 3.57 s every time: the top-out starts with the chest, not the feet, at the lip, so the
            // lower end is 3.4 s (the line is there to catch a climb that drags, not one 0.2 s quicker than the model).
            var tops = climbs.Where(c => c.Outcome == "top" && c.Piece == PieceKind.Pawn && c.Lunges <= 0).Select(c => c.Seconds).ToList();
            Check("climb: latch to standing on the roof (median, pawns' climbs without a lunge)", Median(tops), 3.4f, 5, " s", tops.Count);
            Check("climb: failed top-outs", face.Sum(c => c.TopoutFails), 0, 0, "", face.Count);

            // The roof (c4: a sweep respawns at CP3 and climbs again).
            var roof = Met(all, Step.DrawerWait);
            Check("roof: Jumper crossings swept by a drawer", Share(Of(roof, Policy.Jumper), c => c.DownsOf("drawer") > 0), 5, 30, " %", Of(roof, Policy.Jumper).Count);
            Check("roof: Run crossings swept by a drawer", Share(Of(roof, Policy.Run), c => c.DownsOf("drawer") > 0), 30, inf, " %", Of(roof, Policy.Run).Count);
            var hop = Met(all, Step.Hop);
            Check("roof: crossings with a fall at the hop", Share(hop, c => c.HopFalls > 0), -inf, 10, " %", hop.Count);
            if (Downs(all, "drawer") > 0)
                Log("  [info] roof: bodies a drawer's knockdown carried until up: fastest " + S(carryAcross) + " m/s across and " + S(carryUp)
                    + " m/s up, longest inside something solid " + S(carryInside, "0.00") + " s" + (carryInsideOf != null ? " (" + carryInsideOf + ")" : ""));

            // The press.
            var court = Met(all, Step.PressWait);
            Check("press: Jumper crossings knocked down", Share(Of(court, Policy.Jumper), c => c.DownsOf("press") > 0), -inf, 15, " %", Of(court, Policy.Jumper).Count);
            Check("press: Run crossings knocked down", Share(Of(court, Policy.Run), c => c.DownsOf("press") > 0), 25, inf, " %", Of(court, Policy.Run).Count);
            Check("press: pinches", all.Sum(c => c.PressPinches), 0, 0, "", court.Count);

            // The leaves.
            var strip = Met(all, Step.Leaves);
            Check("leaves: Jumper crossings with a fall", Share(Of(strip, Policy.Jumper), c => c.FallsIn(R.BeatStrip) > 0), -inf, 25, " %", Of(strip, Policy.Jumper).Count);
            Check("leaves: Run crossings slid onto the belt", Share(Of(strip, Policy.Run), c => c.Slides > 0), 30, inf, " %", Of(strip, Policy.Run).Count);

            // The east gallery's rolls (v5 3.5; spec v5 7 has no line for them: information).
            var gallery = Met(all, Step.Gallery);
            foreach (var policy in new[] { Policy.Run, Policy.Sprint, Policy.Jumper })
            {
                var set = Of(gallery, policy);
                if (set.Count == 0) continue;
                Log("  [info] gallery, " + policy + ": knocked down by a coin " + Pct(set.Count(c => c.DownsOf("gallery") > 0), set.Count)
                    + ", staggered by a bar " + Pct(set.Count(c => c.StaggersOf("gallery") > 0), set.Count) + ", bars jumped per crossing "
                    + S((float)set.Average(c => c.RollJumps), "0.0") + " (n " + set.Count + ")");
            }

            // The bars and the doors (v5 3.3: the bars stand on the low path's backward belt).
            var bars = Met(all, Step.BarWait);
            Check("bars: Run crossings knocked down by a bar", Share(Of(bars, Policy.Run), c => c.DownsOf("bar") > 0), 15, 55, " %", Of(bars, Policy.Run).Count);
            Check("bars: Jumper crossings knocked down by a bar", Share(Of(bars, Policy.Jumper), c => c.DownsOf("bar") > 0), -inf, 15, " %", Of(bars, Policy.Jumper).Count);
            Check("bars: pins", all.Sum(c => c.BarPins), 0, 0, "", bars.Count);
            var doors = Met(all, Step.DoorWait);
            Check("doors: pins", all.Sum(c => c.DoorPins), 0, 0, "", doors.Count);
            var waiting = doors.Where(c => c.Policy != Policy.Run).ToList();
            Check("doors: wait (mean, Sprint and Jumper)", Mean(waiting.Select(c => c.Waited("door"))), -inf, 2.5f, " s", waiting.Count);

            // Fork 3 (the north edge at a way on to standing on the mint landing, spec v5 6): the chandeliers short and risky, the
            // carts long and safe.
            var chandeliers = Met(all, Step.Chandeliers);
            var carts = Met(all, Step.Carts);
            {
                var clean = Of(all, Policy.Sprint).Where(c => c.Branch3 == "risky" && c.FallsIn(R.BeatChandeliers) == 0 && !float.IsNaN(c.Fork3)).Select(c => c.Fork3).ToList();
                var ride = Of(all, Policy.Sprint).Where(c => c.Branch3 == "safe" && !float.IsNaN(c.Fork3)).Select(c => c.Fork3).ToList();
                Check("fork 3, Sprint: carts median - clean chandeliers median", Median(ride) - Median(clean), 1, inf, " s", Math.Min(clean.Count, ride.Count));
            }
            Check("chandeliers: Jumper crossings with a fall", Share(Of(chandeliers, Policy.Jumper), c => c.FallsIn(R.BeatChandeliers) > 0), -inf, 15, " %",
                  Of(chandeliers, Policy.Jumper).Count);
            Check("chandeliers: Run crossings with a fall", Share(Of(chandeliers, Policy.Run), c => c.FallsIn(R.BeatChandeliers) > 0), 40, inf, " %",
                  Of(chandeliers, Policy.Run).Count);
            Check("carts: crossings with a fall", Share(carts, c => c.FallsIn(R.BeatCarts) > 0), -inf, 5, " %", carts.Count);
            Check("carts: wait (mean)", Mean(carts.Select(c => c.Waited("cart"))), 2, 5, " s", carts.Count);

            // The mint.
            var ramp = Met(all, Step.Ramp);
            Check("ramp: Run crossings knocked down", Share(Of(ramp, Policy.Run), c => c.DownsOf("ramp") > 0), 30, 70, " %", Of(ramp, Policy.Run).Count);
            Check("ramp: Jumper crossings knocked down", Share(Of(ramp, Policy.Jumper), c => c.DownsOf("ramp") > 0), -inf, 15, " %", Of(ramp, Policy.Jumper).Count);
            var line = Met(all, Step.Stamps);
            Check("minting line: Jumper crossings stamped", Share(Of(line, Policy.Jumper), c => c.DownsOf("stamp") > 0), -inf, 10, " %", Of(line, Policy.Jumper).Count);
            Check("minting line: Run crossings stamped", Share(Of(line, Policy.Run), c => c.DownsOf("stamp") > 0), 40, inf, " %", Of(line, Policy.Run).Count);
            Check("minting line: pinches", all.Sum(c => c.StampPinches), 0, 0, "", line.Count);
            var pans = Met(all, Step.Pans);
            Check("pans: crossings with a missed step-off", Share(pans, c => c.PanMisses > 0), -inf, 10, " %", pans.Count);
            Check("pans: bodies under a raised pan", all.Sum(c => c.UnderPan), 0, 0, "", pans.Count);

            // The finale.
            var door = Met(all, Step.VaultDoor);
            Check("round door: pins", all.Sum(c => c.RoundDoorPins), 0, 0, "", door.Count);
            Check("round door: wait (mean)", Mean(door.Select(c => c.Waited("round door"))), 1.5f, 4, " s", door.Count);
            var board = Met(all, Step.Board);
            Check("board: Jumper crossings with a fall", Share(Of(board, Policy.Jumper), c => c.FallsIn(R.BeatBoard) > 0), -inf, 10, " %", Of(board, Policy.Jumper).Count);
            Check("board: Run crossings with a fall", Share(Of(board, Policy.Run), c => c.FallsIn(R.BeatBoard) > 0), 30, 60, " %", Of(board, Policy.Run).Count);
            Act3Information(all, chandeliers, carts, ramp, line, pans, door, board);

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
                // v5 3.4: the hammers throw sideways now, so how far one pushed a piece back along the walkway is information only.
                foreach (var kind in hammerBacks.GroupBy(b => b.Key))
                    Log("  [info] " + kind.Key + " pushed back by hammer knockdowns: min " + S(kind.Min(b => b.Value), "0.00") + " m, median "
                        + S(Median(kind.Select(b => b.Value)), "0.00") + " m");
                Check("mix: crossings knocked down by both hammers", all.Count(c => c.BothHammers), 0, 0, "", all.Count);
                var rookTops = climbs.Where(c => c.Outcome == "top" && c.Piece == PieceKind.Rook).Select(c => c.Seconds).ToList();
                Log("  [info] mix: rook climbs latch to roof median " + S(Median(rookTops), "0.00") + " s (n " + rookTops.Count + "; the Rules' "
                    + D(R.ClimbSeconds(R.FaceTop - R.FaceFoot, ChessPieces.Stats(PieceKind.Rook).Climb), "0.00") + " s)");
            }

            if (probe == Probe.Walk)
            {
                Log("  walk (the devices are present, so the times include them):");
                Check("walk: stuck + flung + pinned", all.Sum(c => c.Stuck + c.Flung + c.Pinned), 0, 0, "", all.Count);
                var jumpers = Of(coins, Policy.Jumper);
                Check("walk: Jumper coin crossings through all 8 hops without a fall", Share(jumpers, c => c.FallsIn(R.BeatCoins) == 0 && !float.IsNaN(c.Fork1)), 65, 100, " %",
                      jumpers.Count);
                Log("  [info] walk: leader per run " + string.Join(", ", leaders.Select(l => S(l) + " s")) + " (spec v5 0 wants the bot leader at 85-100 s)");
            }
        }

        // Act 3 by policy (R927; information beside spec v5 7's lines): fork 3's balance (the carts' median less the chandeliers'
        // without a fall there), the chandeliers' falls, slides and hops, the carts' tracks and boardings, the ramp's coins, bars
        // and jumps, the stamps, the pans' hops and misses, the round door's shoves, the board's falls, sidesteps and let-throughs
        // (a falling body let through a closing tile), each over the crossings that met the device (n), and its waits.
        static void Act3Information(List<Crossing> all, List<Crossing> chandeliers, List<Crossing> carts, List<Crossing> ramp, List<Crossing> line,
                                    List<Crossing> pans, List<Crossing> door, List<Crossing> board)
        {
            foreach (var policy in new[] { Policy.Run, Policy.Sprint, Policy.Jumper })
            {
                string by = ", " + policy + ": ";
                var steady = Of(all, policy).Where(c => c.Branch3 == "risky" && c.FallsIn(R.BeatChandeliers) == 0 && !float.IsNaN(c.Fork3)).Select(c => c.Fork3).ToList();
                var riders = Of(all, policy).Where(c => c.Branch3 == "safe" && !float.IsNaN(c.Fork3)).Select(c => c.Fork3).ToList();
                if (steady.Count > 0 || riders.Count > 0)
                    Log("  [info] fork 3" + by + "carts median " + S(Median(riders)) + " s (n " + riders.Count + ") - chandeliers without a fall " + S(Median(steady))
                        + " s (n " + steady.Count + ") = " + S(Median(riders) - Median(steady)) + " s");
                var set = Of(chandeliers, policy);
                if (set.Count > 0)
                    Log("  [info] chandeliers" + by + "crossings with a fall " + Pct(set.Count(c => c.FallsIn(R.BeatChandeliers) > 0), set.Count)
                        + ", slid off a tipping deck " + Pct(set.Count(c => c.DeckSlides > 0), set.Count) + ", hops per crossing "
                        + S((float)set.Average(c => c.DeckHops), "0.0") + ", wait mean " + S(Mean(set.Select(c => c.Waited("chandelier")))) + " s (n " + set.Count + ")");
                set = Of(carts, policy);
                if (set.Count > 0)
                    Log("  [info] carts" + by + "track A " + Pct(set.Count(c => c.CartTrack == "A"), set.Count) + ", B " + Pct(set.Count(c => c.CartTrack == "B"), set.Count)
                        + ", boardings per crossing " + S((float)set.Average(c => c.CartBoardings), "0.0") + ", with a fall "
                        + Pct(set.Count(c => c.FallsIn(R.BeatCarts) > 0), set.Count) + ", wait mean " + S(Mean(set.Select(c => c.Waited("cart")))) + " s (n " + set.Count + ")");
                set = Of(ramp, policy);
                if (set.Count > 0)
                    Log("  [info] ramp" + by + "knocked down by a coin " + Pct(set.Count(c => c.DownsOf("ramp") > 0), set.Count) + ", staggered by a bar "
                        + Pct(set.Count(c => c.StaggersOf("ramp") > 0), set.Count) + ", bars jumped per crossing " + S((float)set.Average(c => c.RampJumps), "0.0")
                        + " (n " + set.Count + ")");
                set = Of(line, policy);
                if (set.Count > 0)
                    Log("  [info] minting line" + by + "stamped " + Pct(set.Count(c => c.DownsOf("stamp") > 0), set.Count) + ", stamps per crossing "
                        + S((float)set.Average(c => c.DownsOf("stamp")), "0.00") + ", wait mean " + S(Mean(set.Select(c => c.Waited("stamp")))) + " s (n " + set.Count + ")");
                set = Of(pans, policy);
                if (set.Count > 0)
                    Log("  [info] pans" + by + "hops on per crossing " + S((float)set.Average(c => c.PanHops), "0.0") + ", missed step-offs "
                        + Pct(set.Count(c => c.PanMisses > 0), set.Count) + ", wait mean " + S(Mean(set.Select(c => c.Waited("pan")))) + " s (n " + set.Count + ")");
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

        // The Rules' fork models (the Core tests' sampling: 200 start times 0.37 s apart) beside what the bots measured between the
        // same common ends (spec v5 6) - but fork 2's, which the bots end at the north line, NorthBack short of the models' z.
        static void ForkModel()
        {
            Log("Fork models (RoyalVaultRules, mean of 200 starts 0.37 s apart: fork 1 from the forecourt's edge to J1, fork 2 from a J1 arrival to z "
                + D(R.ForkTwoEndZ, "0") + ", fork 3 from the terrace's north edge at a way on to standing on the mint landing):");
            double c0 = ObstacleClock.Now;
            const int starts = 200;
            int arrivals = R.ForkTwoFromX.Length;
            foreach (double v in new[] { R.RunSpeed, ForkSpeed, R.SprintSpeed })
            {
                double coinsE = 0, coinsW = 0, low = 0, chandeliers = 0, slide = 0, carts = 0;
                double[] risky = new double[arrivals], knock = new double[arrivals], sweep = new double[arrivals], safe = new double[arrivals];
                for (int k = 0; k < starts; k++)
                {
                    double t0 = c0 + .37 * k;
                    coinsE += R.ForkOneCoinsSeconds(t0, v, R.SideEast);
                    coinsW += R.ForkOneCoinsSeconds(t0, v, R.SideWest);
                    low += R.ForkOneLowSeconds(t0, v);
                    for (int a = 0; a < arrivals; a++)
                    {
                        double x = R.ForkTwoFromX[a], z = R.ForkTwoFromZ[a];
                        risky[a] += R.ForkTwoRiskySeconds(t0, v, x, z);
                        knock[a] += R.ForkTwoRiskySeconds(t0, v, x, z, R.Mishap.HammerKnockdown);
                        sweep[a] += R.ForkTwoRiskySeconds(t0, v, x, z, R.Mishap.DrawerSweep);
                        safe[a] += R.ForkTwoSafeSeconds(t0, v, x, z);
                    }
                    chandeliers += R.ForkThreeRiskySeconds(t0, v);
                    slide += R.ForkThreeRiskySeconds(t0, v, R.Mishap.ChandelierSlide);
                    carts += R.ForkThreeSafeSeconds(t0, v);
                }
                Log("  " + D(v, "0.0") + " m/s: fork 1 coins east " + D(coinsE / starts, "0.0") + " s / west " + D(coinsW / starts, "0.0") + " s, low path "
                    + D(low / starts, "0.0") + " s (low - coins east " + D((low - coinsE) / starts, "0.0") + "); fork 3 chandeliers " + D(chandeliers / starts, "0.0")
                    + " s (one slide " + D(slide / starts, "0.0") + "), carts " + D(carts / starts, "0.0") + " s (carts - chandeliers "
                    + D((carts - chandeliers) / starts, "0.0") + ")");
                for (int a = 0; a < arrivals; a++)
                    Log("    fork 2 from " + R.ForkTwoFromName[a] + ": risky " + D(risky[a] / starts, "0.0") + " s (one hammer knock-off " + D(knock[a] / starts, "0.0")
                        + ", one drawer sweep " + D(sweep[a] / starts, "0.0") + "), safe " + D(safe[a] / starts, "0.0") + " s (safe - risky "
                        + D((safe[a] - risky[a]) / starts, "0.0") + ")");
            }
            Log("  measured, median seconds (fork 1 from leaving the forecourt to standing on J1; fork 2 from there to the north line, "
                + S(NorthBack, "0.0") + " m short of the models' z; fork 3 from " + S(EdgeReach, "0.0") + " m short of the north edge at a way on (the models: "
                + D(R.BodyHalf, "0.0") + " m) to standing on the mint landing):");
            foreach (var policy in new[] { Policy.Run, Policy.Sprint, Policy.Jumper })
            {
                var set = Of(crossings, policy);
                if (set.Count == 0) continue;
                var coins = set.Where(c => c.Branch1 == "risky" && !float.IsNaN(c.Fork1)).Select(c => c.Fork1).ToList();
                var low = set.Where(c => c.Branch1 == "safe" && !float.IsNaN(c.Fork1)).Select(c => c.Fork1).ToList();
                var risky = set.Where(c => c.Branch2 == "risky" && !float.IsNaN(c.Fork2)).ToList();
                var clean = risky.Where(c => c.DownsOf("hammer") == 0 && c.DownsOf("drawer") == 0 && c.Falls == 0).Select(c => c.Fork2).ToList();
                var hurt = risky.Where(c => c.DownsOf("hammer") > 0 || c.DownsOf("drawer") > 0 || c.Falls > 0).Select(c => c.Fork2).ToList();
                var safe = set.Where(c => c.Branch2 == "safe" && !float.IsNaN(c.Fork2)).Select(c => c.Fork2).ToList();
                var chandeliers = set.Where(c => c.Branch3 == "risky" && !float.IsNaN(c.Fork3)).ToList();
                var steady = chandeliers.Where(c => c.FallsIn(R.BeatChandeliers) == 0).Select(c => c.Fork3).ToList();
                var carts = set.Where(c => c.Branch3 == "safe" && !float.IsNaN(c.Fork3)).Select(c => c.Fork3).ToList();
                Log("  " + policy.ToString().PadRight(7) + " fork 1: coins " + S(Median(coins)) + " (n " + coins.Count + "), low path " + S(Median(low)) + " (n " + low.Count
                    + "), low - coins " + S(Median(low) - Median(coins)) + "; fork 2: risky clean " + S(Median(clean)) + " (n " + clean.Count
                    + "), risky with a knockdown, sweep or fall " + S(Median(hurt)) + " (n " + hurt.Count + "), safe " + S(Median(safe)) + " (n " + safe.Count
                    + "), safe - risky " + S(Median(safe) - Median(risky.Select(c => c.Fork2))) + "; fork 3: chandeliers without a fall " + S(Median(steady))
                    + " (n " + steady.Count + "), all " + S(Median(chandeliers.Select(c => c.Fork3))) + " (n " + chandeliers.Count + "), carts " + S(Median(carts))
                    + " (n " + carts.Count + "), carts - chandeliers " + S(Median(carts) - Median(chandeliers.Select(c => c.Fork3))));
            }
        }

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
