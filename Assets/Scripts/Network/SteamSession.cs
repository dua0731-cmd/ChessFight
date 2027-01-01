using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Steamworks;
using UnityEngine;

namespace ChessFight.Network
{
    // Steam supplies discovery, invitations and authenticated peer IDs. This class
    // supplies party-sized admissions; lobby search itself is NOT matchmaking.
    // R918: the practice yard's own room (the waiting room) is in SteamSession.Yard.cs.
    public sealed partial class SteamSession : IDisposable
    {
        // v2: jump travels as a press count (MotionProtocol "CFF2").
        // v3: parties and matches carry a game mode, and search filters on it.
        //     A v2 build would ignore the filter and walk into another mode's room.
        // v4: the ragdoll lab's input packet carries the ability keys, interact and
        //     the aim (RagdollNetProtocol "CFR2"). A v3 lab build would drop them.
        // v5: the ragdoll lab's snapshot carries the struggle meter ("CFR3"), so a
        //     client sees how close a grabbed pawn is to breaking free.
        // v6: the lab's input carries the left button held and its snapshot the pawn's
        //     grappling hook (RagdollNetProtocol "CFR4", Queen of the Hill M5).
        // v7: the lab's snapshot carries each pawn's piece ("CFR5", Queen of the Hill M11).
        // v8: physical Sword Fight weapon poses (CFS2, channel 33); CFR4 input is unchanged.
        //     v8-v10 grew on JY-gpt_gamemode/JY-kingrush, v7 on JY-ragdoll_v2, side by side.
        // v11: JY-kingrush with feature/ui-sample-b merged in: the Sword Fight rules of
        //      v10 and the lab snapshot's piece byte of v7 ("CFR5") in one build.
        // v12: the host role can move (Docs/Network/HOST.md; "v8" on claude/host-migration):
        //      the match room carries "epoch" and "successors", members publish "fit",
        //      "base", "loc" and "claim". A v11 build would end the match where a v12
        //      build hands it over.
        // v13: the match loads behind a loading screen and starts together: members
        //      publish "load" (0-100) and the host "go", the shared start time
        //      (MatchStart). A v12 build never reports ready, so a v13 room would sit
        //      out its whole wait for it.
        // v14: a started match refills the seats of players who left from matchmaking
        //      (Backfill): the room carries "open", "seats" and "held", and search
        //      filters on "open" instead of "phase". A v13 host would ignore requests
        //      for its empty seats. Leaving a started match takes only the leaver
        //      out, and party members publish the match they play ("match").
        // v15: the lab's snapshot carries the host's obstacle time ("CFR6", "v8" on JY-lobby), so
        //      clients draw moving obstacles where the host had them instead of on their own
        //      Steam clock.
        // v16 (main, R92): the 폰 러쉬 match is Pawn Rush course 01 run by the host over SteamPawnRushLink
        //      (ragdoll inputs and snapshots plus the course state "CFP1" on channel 34). A v15 build
        //      would load the old capsule scene for the same mode.
        // v16 (R111, skill branch): the lab's piece skills online ("CFR7"): the lab input carries press
        //      counts, the piece asked for and the skill moments' confirmation; a skills packet goes
        //      with every snapshot.
        // v17 (R112, branch skill-network-test): the lab input also carries the client's round trip,
        //      playback delay and loss ("CFR8") for the host's test screen.
        // v18 (R121, branch skill-network-test): the Sword Fight skill test online ("CFR9").
        // v19 (R124): main and skill-network-test merged; ragdoll positions carry a +-320 m range
        //      ("CFRA") so Pawn Rush course 01 (z up to 246 m) is no longer clamped at 80 m on clients.
        // v20 (R125): the piece skills, the promotion pads and the crown finish in the 폰 러쉬 match: its input is
        //      the lab's (press counts, the skill press), a skills packet goes with every snapshot, the course
        //      state is "CFP2" (pads, race clock, finishers, winner), skill positions span +-320 m ("CFRB").
        // v21 (R126): the 폰 러쉬 course state is "CFP3" (the host's time, each station's game block), the snapshot
        //      carries the host's obstacle time, the start bar drops on the shared start, mini-games v1.0.
        // v22 (R130): the course state is "CFP4" (who chooses a piece on each promotion pad), and a client's lab
        //      input's pieceAsk / pieceSeq is that player's chosen piece in the 폰 러쉬 match.
        // v23 (R153 on urp-conversion, from skill-network-test): the lab input carries the emote ask ("CFRC").
        // v24 (R149·R150, merged with v23 on 10-24): the Sword Fight match is the prototype (spec v1.0) on the lab's link over this session
        //      (SteamMatchLabLink, channel 35): the skills online, and its match state as text (TypeMatch).
        // v25 (R295): a member's "claim" counts only from the next host in line and only one epoch above what a PC
        //      can see (HostElection.Follow). A v24 build follows any claim, so the two would pick different hosts.
        // v26 (R297): the ragdoll snapshot's pawn is 65 bytes instead of 74 ("CFRD", RagdollWire): a v25 build drops
        //      every snapshot of a v26 host, so the two must not meet in one room.
        // v27 (R503 [5]): a successor takes over a silent host only once another seated player says it does not hear
        //      that host either (member data "quiet"). A v26 player never says so, so a v27 successor would never
        //      take over a silent host in a room with one.
        //      R504 (the same number: neither was ever built or sent out): the one after a next host in line that never
        //      steps in may pass it over (member data "past", HostElection.Follow). A v26 player does not follow it.
        // v28 (R508): the 폰 러쉬 match is the section round (PawnRush_Round, drawn from the match's number) and its
        //      course state is CFP5 (as many stations as the course has, the sections' own bytes). A v27 build would load
        //      course 01 and drop every CFP5 state.
        // v29 (R516): the section round's mini-game stations have promotion pads; their spent bits and choosers ride the
        //      course state (the same CFP5 bytes, now read for a round). A v28 host never sends them, so a v29 PC's pads
        //      would never work with it.
        // v30 (R517): a corridor (10 m) stands between every two sections of the round, so every section after the first
        //      lies further on. A v29 PC would put the host's pawns beside its own course; a build's tag is only its
        //      version (the same between two dev builds), so the protocol keeps them apart.
        //      R518 (the same number: v30 was pushed the same hour and never built or sent out): the round's war room
        //      conveyor belt stands still on its carriage. The host moves every pawn, so a build from between the two
        //      would only show a belt the host does not push with.
        // v31 (R524): G's king escort road ends on e8 (31.5 m), no longer 1.4 m on into the team door's tunnel. The wire
        //      is the same, but a v30 host would keep the sled moving past where a v31 PC draws it stopped, and a v30
        //      build was handed out (the 11-09 build, R523), so the two must not meet in one room.
        // v32 (R528): B's planks are things to grab and carry (user 11-09 list 2): the station's block is a PlankBoard
        //      (every plank's state, its carrier's seat or where it lies) in place of the carriers' seats and the piles'
        //      stock, so a v31 PC would read a v32 host's block as nonsense.
        // v33 (R532): the Royal Carriage Yard's centre way is a loading yard (stable carriages, a bolting horse, crane
        //      crates) in place of the carousel. The wire is the same, but a v32 PC would draw the carousel where a v33
        //      host knocks pawns with carriages and crates, and v32 builds were handed out, so the two must not meet.
        // v34 (R533): the room's manager is apart from its host (room data "manager", "kicked"; the manager's asks as
        //      "manage" requests in the room's chat). A v33 host would never answer a v34 manager's start, and a v33
        //      player would take the host for the one who starts.
        // v35 (R538): a started match takes back only the players it started with (room data "starters"); it is never
        //      offered to matchmaking again ("open" stays 0 after the start, "held" is gone). The Pawn Rush course state
        //      carries every seat's checkpoint and piece (CFP6). A v34 searcher would still walk into a v34 host's
        //      started match, and a v34 host would seat a stranger in a v35 player's match.
        // v36 (R541): every point on the ragdoll wire is a WirePoint - x and z over +-8388 m, y over +-320 m - instead of
        //      16 bits over +-320 m ("CFRE": the snapshot's hips and hook, 67 and 76 bytes a pawn; the skills packet; the
        //      Sword Fight input's aimed point). The section round runs to z 580 m and a v35 client drew every pawn past
        //      z 320 m pinned there (11-11 online test: an unseen wall on the grand stair hall's last glass stones). A v35
        //      PC drops every v36 ragdoll packet.
        // v37 (R543): the Pawn Rush mini-games are built for the size the teams started with (room data "seats": 3 to 6
        //      a side, MiniGameScale) - another board, other towers, another number of statues, kings and planks, the
        //      king's road drawn from a seed - and several games' blocks are laid out anew (A, B, F, G). A v36 PC would
        //      build six a side's old games beside a v37 host's and read its blocks wrongly.
        // v38 (R616): the round's last section - four turrets on the corners of the conveyor's well firing in turn at the
        //      carriage (TurretVolleys, drawn from the section's seed) instead of the goal's three rooks, and the finish
        //      beyond the great door, a PushGate whose progress rides in the course state (two more bytes of the
        //      sections' parts) with a second checkpoint behind it. A v37 PC would draw other shots, end the round on
        //      the star platform and read the parts' bytes two short.
        // v39 (R624): Sword Fight's pieces are picked on the entrance screen before the scene (member data "pick",
        //      SwordPickDraft) and the scene's host starts with them, holding the pick until the shared start. A v38 host
        //      would open its own 15 s pick in the scene over picks already made.
        // v40 (R644): the waiting room's host role moves like a running match's - a numbered record ("wepoch"), the
        //      order of succession ("successors" before the start too), members' "wclaim" / "wquiet" - and a room's
        //      ownership moves only once the new host has answered (its claim at the record's number). A v39 PC would
        //      close a waiting room a v40 PC keeps, and never answer a v40 handover.
        // v41 (R653): the garden no longer serializes its two shortcut lotus pads. The ending's
        // barriers and seeded airborne volleys require the same geometry and timing on every peer.
        // v42 (R655): the Sword Fight match state carries the host's board square side (13th header field, 2 or 2.5 m);
        //      clients build that board instead of choosing one from the fighters they knew of during the pick. A v41
        //      client would refuse every v42 match text, and a v41 host's board could still differ from a client's.
        // v43 (R659): the Royal Carriage Yard's two zones built anew - the yard's roaming fleet is five horse-drawn
        //      carriages between storage sheds, kept apart in time (another RoamingFleet.Yard and seed list), and the
        //      arena is the loading and sorting yard (the cargo ramps gone; four crane lines, two giant chests'
        //      shockwaves, sorting docks; the one lifting wheel as before). The wire is the same, but a v42 PC would draw the old yard where a v43
        //      host knocks pawns with other bodies, and its carriages would dance another dance.
        // v44 (R661): the loading and sorting yard rebuilt as a flow of cargo - a conveyor across the yard, three storage
        //      rows whose cranes keep moving their gaps, the heavy berth's chest set down on its chains (the crane lines,
        //      the two slamming chests and the sorting docks gone). The wire is the same, but a v43 PC would draw the old
        //      yard where a v44 host knocks pawns with other obstacles.
        // v45 (R662): the sorting yard 17 m longer (the section's exit at z 181, not 164) and recomposed - the conveyor,
        //      a storage row, two slewing timber cranes, a loft whose two hoist pairs lift pallets to its deck, a second
        //      row, the heavy berth. The wire is the same, but a v44 PC would build a shorter section (the next one placed
        //      17 m south of the host's) and draw a yard whose cranes and pallets are not there.
        // v46 (R679): the war room's battery is six turrets (two more half way along the well) firing a volley every
        //      1.5 s (was four, every 2 s) with a wider shot. Nothing new is sent, but a v45 PC would draw four turrets'
        //      other shots where a v46 host knocks pawns down.
        // v47 (R680): the garden's and the grand stair hall's obstacles run faster and more often (the spin bars, the
        //      geysers' and sluice gates' and robot arms' cycles, the boats; the rolls, the chandeliers, the hammers, the
        //      falling pieces, the guard knights, the wind vents). Nothing new is sent, but every PC works these out of
        //      the shared clock: a v46 PC would draw them elsewhere than a v47 host knocks pawns with them.
        // v48 (R686): J, the knight's road, is two to four roads side by side with a king's tub that two gold tubs raise
        //      (KnightRoad), larger tubs, and a game block of five bytes (was three: the gold tubs pressed and how far up
        //      the king's tub is). A v47 PC would build the one old chain and read the block two short.
        // v49 (R688): a round is six sections - obstacle, mini-game, obstacle, mini-game, the war room as the late
        //      obstacle section, an ending (a stand-in with the finish) - instead of seven with a third mini-game and the
        //      finish inside the war room. A v48 PC would build another round from the same seed.
        // v50 (R691): the round's second mini-game is drawn from seven rooms, not four - the king's three (G, H, I)
        //      are back in the section set. A v49 PC would pick another room from the same seed.
        // v51 (R693): a public room starts by itself once it is a minute old with even sides (room data "born"), and no
        //      screen offers its manager a start any more. A v50 host would wait for a start nobody can give.
        // v52 (R694): a room a player made has four spectators' seats (sixteen in the room, room data "spec"), players
        //      change sides (asks "seat" and "move"), and a party that fits no side is seated apart. A v51 host knows
        //      none of it; a v51 player moved to a spectator's seat would think its seat lost.
        // v53 (R697): a Pawn Rush room a player made starts with its spectators' seats taken and its spectators go
        //      into the match - the host sends them its snapshots, state and skills. A v52 host would not start such a
        //      room, and a v52 spectator would stay behind in it.
        // v54 (seoungtest R677-R686 merged): the Royal Carriage Yard as the seoungtest branch left it - its teams turn
        //      about their coach's rear axle (RoamingFleet pivots, the pair walking round it on the swung-out forecarriage)
        //      with the yard's seeds vetted again, the slewing cranes' loads trip a pawn before letting it through
        //      (YardImpact), and the course obstacles' hit sounds ride the effect stream as the last SkillFxKind
        //      (CourseHit). The wire is the same, but a v53 PC would draw the teams on other paths than a v54 host's.
        // v55 (R703): a room a player made carries the round's flow rules (room data "rules", the manager's ask
        //      "rules"): relief for the obstacle section before a cleared mini-game, the other team's gate opening
        //      20 s after one team's clear. A v54 PC would play the same room by the old flow.
        // v56 (R704): the flow rule "모여서 발판" can be picked, and the course state's station flags carry the gate
        //      (bit 2) apart from the game's done: under that rule a cleared game's gate opens when most of the team
        //      stands on the pad before it. A v55 PC would open the gate on the clear.
        // v57 (R705, seoungtest R688 merged): J's two gold tubs must be stood on at the same time (two players) and the
        //      king's tub then stays up 8 s; the pressed byte carries a third bit (held up). A v56 host would let one
        //      player raise it alone. (The mini-game rooms' new effects and sounds send nothing.)
        // v58 (R706, seoungtest R689 brought in): the late obstacle section draws from two prefabs - the war room and the
        //      Royal Library with its giant chess (Late_3-1_RoyalLibrary) - and the library sends 33 bytes of section
        //      state (the chess start, the door, the typewriter's keys, the crushed pawns). A v57 PC would always build
        //      the war room where a v58 host may build the library (every later section 300 m off) and read the state's
        //      section bytes out of step.
        // v59 (R707): the flow rule "왕좌 차지전" can be picked. Under it the round's ending section carries the
        //      contest in the course state (seven more part bytes: begun and who holds, the two teams' times and
        //      targets), and the win is the contest's. A v58 PC would count those bytes as another part's and end
        //      the round on the first majority.
        // v60 (R727): the Royal Observatory (Late_3-2_RoyalObservatory) is a round's late obstacle option beside the war
        //      room and the Royal Library - it was a draft the rounds never drew. A v59 PC would draw another section from
        //      the same seed. The observatory sends nothing (its devices run on the shared clock).
        // v61 (R733): the royal water garden's and the grand stair hall's checkpoint triggers cover the floor each stands on
        //      (they were 2 m strips a runner could pass beside). A v60 PC would reach other checkpoints on the same run.
        // v62 (R827): the grand stair hall gets a checkpoint over the royal balcony (CP7) and its exit terrace becomes CP8;
        //      the seats' checkpoints go over the wire by order (PawnRushNetState), so a v61 PC would read them one off.
        // v63 (R840, branch JY-audience-hall merged 11-25; the branch's builds were v61.hall1 - hall4):
        // hall1 (11-21): the round's ending is the king's audience hall graybox (Final_AudienceHall)
        //      instead of the temporary floor, and under "왕좌 차지전" the teams stand across the hall and the platform waits
        //      3 s. A v62 PC would build the other ending.
        // hall2: the last slot may draw the halls B, C and D too, and the room rule "엔딩 맵" pins one (rules bits 8-10);
        //      under "왕좌 차지전" each hall says where the rows stand and hall C sends a team's falls to its own alcove.
        // hall3: the room rule "엔딩 시작" (rules bit 11) - under "30초 뒤 소환" the throne contest's first byte carries the
        //      summons' countdown (bit 3), and the others count its 30 s from when they hear it.
        // hall4: the kings' summons onto the chessboard - no new bytes, but the halls are
        // built differently (boards on the floor, hall B's nave columns) and everyone is carried, not stood in rows.
        // v64 (R960): the grand banquet hall (Mid_2-4_GrandBanquetHall) is a round's middle obstacle option beside the
        //      grand stair hall - it was a draft the rounds never drew. A v63 PC would draw the stair hall from every
        //      seed. The hall sends its loose chandeliers (LooseChandeliers: a byte a pair, five, in the section
        //      state); its relief - the easy way - is laid by every PC for itself, like the other sections'.
        // v65 (R962): the rules number reads differently - relief once one team has cleared is 0 (the default, random
        //      matching included) and off is 1, the throne contest and its summons are no settings (bits 4 and 11 unused);
        //      random matching is by size - a party picks N a side (party data "size"), a room matchmaking made says its
        //      size (room data "size", a search filter), seats N a side and starts when 2N are in; the start a minute-old
        //      room with even sides gave itself (v51) is gone. An older build would seat six a side and read the rules
        //      wrongly, so the two never meet.
        // (R963: the retired throne contest's code is taken out. No v65 room could start it, so its seven part bytes
        //      (v59) and its summons bit (hall3) were never sent by a v65 build; the halls are built as they were and
        //      the rules number packs the same. Nothing on the wire changes: the protocol stays v65.)
        // JY-skill-lab's builds (v59.skilllab2 .. skilllab26, merged onto v63 on 2026-11-26 for the skill test mode):
        // skilllab2: the skill state carries the skill under way and two more cooldowns (36 bytes), the skill loadout
        // and the changes to it go over the match (two new packets), and the rules have a third skill choice.
        // skilllab3: six more skills can sit in a slot (Queen of the Hill's, numbers 44..49); an older build would not
        // run them.
        // skilllab5: the king has a row in the loadout (six rows: its packet is 40 bytes and the numbers of a change
        // moved), three more skills can sit in a slot (43, 71, 72), and a piece's skill state has one more flag (heavy
        // feet).
        // skilllab6: the skill pool's plan 1 - four more skills can sit in a slot (81..84), a sixth loadout that comes with
        // the game, the hand feel's effect moment, one more flag in a piece's skill state (the queen may check again), and
        // the rook's state says when the rook flies to what its chain caught.
        // skilllab7: the pool's plan 3 basics - three more skills can sit in a slot (85..87) and a seventh loadout that
        // comes with the game.
        // skilllab8: the pool's plan 3 mids - two more skills can sit in a slot (88, 89), and the fork and the pin play as
        // the pool's (another state in the same fields).
        // skilllab9: the pool's plan 2 - three more skills can sit in a slot (90..92), an eighth loadout that comes with the
        // game, and the growing system plays a row's second slot from stage 2.
        // skilllab10: the pool's plan 3 ultimates - six more skills can sit in a slot (93..98) on a gauge.
        // skilllab11: the kits' second version - four slots a row (F, E, R, Q: the loadout's bytes and change numbers), a
        // ninth loadout that comes with the game, and new skills that can sit in a slot (99..).
        // skilllab12: its ultimate gauge, map crowns and the 7th rank (103: one more skill for a slot, new moments).
        // skilllab13: the team's comeback ultimates (104..109, a team gauge) and the room's fifth rule (the crown
        // platform held 1.5 s: a bit more in the room's rules number).
        // skilllab14: the sets 1안-a and 2안-a - eight more skills for a slot (110..117), two more loadouts that come with
        // the game, and the ultimate slot played under every system.
        // skilllab15: the knight's family fork (118: one more skill for a slot) and the ultimates' shared cast's moments.
        // skilllab16: the knight's two ultimates played from start to end (a timed press's moment, no rooted cast).
        // skilllab17: the six driven ultimates (119..124) and the set 3안-b's queen (125, 126): more skills for a slot, the
        // driven ones' moments (DriveLand, DriveLine, DriveWarn, DriveState).
        // skilllab22: the set 4판 (136..170, a fourteenth loadout that comes with the game), its hindrances in the skill
        // state's Flags3 bits 2-5 and its moments (S4Cc .. S4Puddle).
        // skilllab23: the set 4판's bundle 나 (fourteen skills built, a fifteenth loadout, the moments S4Poison .. S4Sac).
        // skilllab24: the set 4판's bundle 다 (ten skills built, a sixteenth loadout, the moments S4Promo .. S4Gambit, the hindrance
        // "묶임" on the bishop's pin).
        // skilllab25: the user's own ten (JY, 171..180, a seventeenth loadout), two more hindrances (납작이 10, 멈춤 11) and
        // their moments (S4Flat, JyStep ..).
        // skilllab26: the loadout's slot count (1..3) and the support slot's switch, in its flags byte (11-26).
        // skilllab27: the set 4판's round 1 under the movement rule (USER_SKILLS 9장): the moments S4Return and S4Teeter.
        // skilltest1 (JY-skill-test-mode, 11-26): v63 with the skill lab in it and the mode 폰 러쉬-스킬 테스트
        //      (GameModes.PawnRushSkillTest): the skill state, the loadout packets (RagdollNetProtocol types 13, 14: main's
        //      12 is the unstuck ask) and the skills' moments. A v63 PC would not read them. v64 when it goes into main.
        // skilltest2 (11-26 night): skilllab27 merged in - the round-1 skills under the movement rule (S4Return, S4Teeter).
        // skilltest3 (11-27): each player's own slots (TypeSlots, TypeSlotsAsk), the skill test's options in the loadout
        // (the ultimate, the cooldowns, the unlock cheat, the teams' mini-games), the R key counted in the lab input.
        // v66 (R965, 2026-11-30): JY-skill-test-1127 merged into main - the skill lab's skill system in every Pawn Rush
        //      round (the loadout packets, the skill state, the skills' moments of skilltest3 above), the developers'
        //      skill tree and the options the room's manager alone changes and everyone plays, the slots' unlock timing
        //      (open at once / after the mini-games / the pawn's three), the 1st confirmed skills (the pawn's two steps
        //      and diagonal hit apart: 181), the skill test mode gone into Pawn Rush. A v65 PC would not read them.
        // v67 (R967, 2026-12-01): the emotes in the game, Ctrl+1 .. - the lab input's emote ask now means the key's slot
        //      (EmoteSlots, 1..5; the retired pose emotes' 1..4 are gone), the host's new moment SkillFxKind.Emote that
        //      every PC plays, and the practice yard's packet YardWire.TypeEmote. A v66 PC would neither play nor send them.
        // v68 (R992, 2026-12-03): the royal vault (Late_3-3_RoyalVault) is a round's late obstacle option beside the war
        //      room, the Royal Library and the observatory - it was a draft the rounds never drew. A v67 PC would draw
        //      another room from the same seed. The vault sends its guards (24 bytes) and its scales (4 bytes) in the
        //      section state.
        // v69 (R1003, 2026-12-04): the royal vault's round door is a bank vault's leaf on a hinge that swings out over the
        //      balcony (DoorAngle) instead of rolling along its pocket, the balcony 3 m deeper and the coin chute ramp 3 m
        //      shorter (CP7 moved). A v68 PC would build another course and see the door elsewhere.
        // v70 (R1011, 2026-12-05): matchmaking's gaps from the 12-05 load simulation - a room found by random matching
        //      moves whole parties across to seat a newcomer and says the largest party it can still seat (room data
        //      "fit", what searches compare), any seated party moves into an older room it fits, used grant_ keys are
        //      deleted, a member that could not get in says so ("cancel" "fail:..."), Sword Fight is four a side in
        //      random matching. A v69 PC would neither read "fit" nor tell a failed member from one that cancelled.
        // v71 (12-05, Pawn Rush's first fun test, 폰러쉬-스킬-재미_12-05; the one switch PawnRushFunTest, -funTest off): the
        //      tease loop's - the lab input's emote ask may be the tease key (PawnRushTease.Ask = 10, past every emote slot;
        //      a v70 host would throw away a client's whole input packet over it, again with every packet until the next
        //      ask) and the host's moment SkillFxKind.Tease (the blames with the skill's number in its size, the revenges
        //      and the teases; last in the list) that every PC draws - and the other parts' new moments on kinds already
        //      there, which a v70 PC would draw wrong: 175's rubber pin (JyBeam 20-22), 176's head bonk (S4Bonk 2) and the
        //      knight's way home (S4Return 50-54), 143's snort (S3Kick 0 with a size), the carpet's wind-up and rewind
        //      (S4Carpet 5-7), 164's push (S4Shout 2), the rook's "쿵!" (S4Say 200); and the room's rules bits 12-14 (the
        //      promotion count and the same-piece rule), and room data "funTest" (the room maker's switch, which every PC
        //      of the match plays by). The packets' layout is unchanged.
        // JY-sword-rework's builds (v70.sfrework1 ..; the plain next number when it goes into main - v72 below):
        // sfrework1 (2026-12-05): Sword Fight's two new versions beside it, 다듬은 판 and 확장판 - their own mode keys
        //      (swordfight_retouch, swordfight_expansion: picked on 소드 파이트's card, matchmaking pairs only parties that
        //      picked the same one, the room says which one it plays), the version's switches and numbers in the match
        //      text's fourth part (RagdollNetProtocol.MaxMatchText 400 -> 700), the ultimate's key (Q) in the sword input's
        //      third press count, the new moments (SfFxKind ChargeStart .. UltEnd). A v70 PC would know none of the keys
        //      and read none of it, so prototype builds never meet main's rooms.
        // sfrework2 (2026-12-06, round5 network-2): the match text's fourth part ends with the board squares the host has
        //      out (a sixth field, hex: SwordMatchState.Off), so a client keeps a held square out as long as the host,
        //      a late joiner takes it out and a new host starts from it. An sfrework1 PC refuses a group of six fields
        //      and would drop every text of the new versions.
        // sfrework3 (2026-12-06, JY: "5킬 생길때마다 맵 상에 박스가 생기고 ... 폰러시에서 만들던 궁극기"): 확장판's ultimate
        //      comes out of a box - the fourth part's first group gets a seventh field, the boxes (SwordMatchState.Boxes) -
        //      and plays the piece's Pawn Rush ultimate (its skill frames and moments ride the link as in Pawn Rush). An
        //      sfrework2 PC refuses a group of seven fields.
        // v72 (R1017, 2026-12-07, main merges JY-pawnrush-fun-test and JY-sword-rework-next): v71 and sfrework3 together
        //      in one build. A v71 PC knows neither Sword Fight version's keys nor reads their match text; an sfrework3 PC
        //      neither reads the fun test's room data nor sends or reads its tease ask and moments.
        // JY-ending-throne-hall's builds (onto v70): hallE1 (2026-12-06): the last slot may draw hall E, the throne
        //      stair of JY's concept art (ThroneHallSection), and the room rule "엔딩 맵" has it as its sixth choice
        //      (rules bits 8-10 = 5). A v70 PC would draw another ending from the same seed.
        // v73 (R1021, 2026-12-07, main merges JY-ending-throne-hall): v72 with hallE1 - the last slot may draw hall E
        //      and "엔딩 맵" has it as its sixth choice. A v72 PC would draw another ending from the same seed.
        // v74 (R1025, 2026-12-08, user 12-07 2v2 test "정원 코스에서 배 교차로가 확실히 나올 수 있게"): the royal water
        //      garden's neighbouring boat lanes run opposite ways (RoyalWaterGarden.RollBoatLanes). A v73 PC would roll
        //      other boats from the same seed.
        // v74 (R1025, 2026-12-08, the user fixes one Sword Fight - LOCKED, HANDOFF §4 rule 16): "swordfight" plays
        //      SwordVariant.Final (4:00 more falls wins, Classic's ghost passes, Expansion's hits and charged cut, F and E
        //      from the start, Retouch's light ultimate), so its match text carries the fourth part with variant 3, which
        //      a v73 PC refuses; "swordfight_retouch" and "swordfight_expansion" are gone (a v73 PC could still ask for them).
        // v75 (R1034, 2026-12-09, the user's Pawn Rush skill priority, Docs/Skills/PAWN_RUSH_SKILL_PRIORITY_v0.1.md): the
        //      host judges skills by new rules (walls block straight skills, the stronger hindrance wins, a respawn's 2 s
        //      guard) and tells every PC of a respawn's guard (SkillFxKind.RespawnGuard) for the enemies' blink. A v74 host
        //      would judge the old way and send no blink.
        // v75 (R1027, 2026-12-09, user 12-09 on the banquet hall): the waltz's couples are bigger and seven, not ten (a
        //      queen's gold collar is held to ride), beat 5 is the timpani (the curtain stands open), the dais's empty
        //      ends are screened off. A v74 PC would build another hall: other couples on the clock, other floors.
        // v76 (R1039 commit, 2026-12-09, main takes both v75s): the banquet hall's v75 (R1027 banquet) with this side's
        //      Sword Fight lock (R1025 sword) and skill priority (R1034) in one build. A v75 PC of either kind lacks the other.
        // v77 (R1041, 2026-12-09, user 12-09 "마지막 왕좌 구간도 최신 버전으로 ... 빌드로 보니까 그레이 박스만"): the room
        //      rule "엔딩 맵"'s first choice (every random match) pins hall E, the ending with art, instead of drawing among
        //      A-E (four gray boxes); the draw is choice 6. A v76 PC would end in another hall.
        // v78 (R1042, 2026-12-09, user 12-09 "왕좌는 가장 마지막에 만든 맵 하나로 통일할거야"): hall E is the ending slot's
        //      only prefab (A-D its drafts) and "엔딩 맵" has no other choice. A v77 host could still pin A-D.
        // v79 (R1043, 2026-12-09, user 12-09 "대기열 중 광장(연습장), 튜토리얼 맵에 적용되어있는 폰의 스킬은 예전 버전 스킬이야.
        //      최신 버전으로 업데이트 해줘"): the practice yard plays the match's skills (the 1st confirmed loadout) and sends
        //      them as a match does - the skills packet with the snapshots, the input's skill moment ack (YardWire.InputBytes
        //      35). A v78 PC in the same yard would play the old skills and drop the new input.
        // v80 (R1045, 2026-12-09, user 12-09 on the banquet hall's stage: "커튼은 이제 의미 없으니 없애주고, 바이올린은 위에
        //      있고 팀파니는 왜 아래 있는지 모르겠어. 그리고 왈츠에서 내릴 때도 떨어지는게 아니라 단상 높이를 높여서
        //      걸어나가는걸로 해줘"): the curtain is gone, a rostrum level with the queens' shoulders stands on the stage's front,
        //      the timpani are on the stage, the orchestra's floor ends a run. A v79 PC would build another hall.
        // v81 (R1048, 2026-12-09, user 12-09 "커스텀 매치 끝나고 게임 재시작 시 그 인원 그대로 다시 커스텀 맵 화면으로
        //      돌아오는거"): a room a player made opens again after its match (SteamSession.Again.cs) - room data "round",
        //      member data "back", the match's own keys emptied and the waiting room's host record numbered on. A v80 PC
        //      would leave the room on its result and take the next match's start for the finished one's.
        // v82 (R1049, 2026-12-09, the user's Sword Fight skill priority - "전부 권장안으로" on D1-D11 of
        //      Docs/Skills/SWORD_FIGHT_SKILL_PRIORITY_v0.1.md): the host judges the sword, F, E and the ultimates by the
        //      ladder (a piece driving its ultimate is not struck or stopped, ultimates pass each other and take the
        //      downed, a skill's active part holds against a lower tier, a seized piece is its holder's alone). Nothing new
        //      on the wire - but a v81 host would judge the old way, so the two do not meet.
        // v83 (R1051, 2026-12-09, the team's QA list 16 · 17 brought over from the 12.9-test branch - user 12-09 "12.9테스트를
        //      했는데 거기에 main에 없던 스테미나 UI나 이런 부분을 맞춰줘"; QA: "폰러시 출발 전에 왕좌부터 시작 지점까지 카메라
        //      무빙으로 전체 코스를 한 번 보여준 후 3,2,1 출발"): a Pawn Rush round's start bar sinks PawnRushIntroFly.FlySeconds
        //      (7 s) later, after the course fly-over. A v82 PC would set off 7 s before everyone else. The 12.9-test build
        //      called this v80, the same string as R1045's v80 here, so main skips to v83 to meet neither of them.
        // v84 (R1052, 2026-12-09, the 11-PC test: a host that left handed the match to a player already gone, and three PCs
        //      took it over at once): a running match's line of succession is the waiting room's - member data "past" names
        //      everyone a claim passes over (HostElection.FollowLine), not one player - and the room keeps the spectators it
        //      started with ("watchers") so they may come back to watch. A v83 PC would not count a claim that passes two.
        // v85 (R1056, 2026-12-12, the user's pick of R1055 "이대로 짓기" - the easy way only where a beat stays hard once its
        //      obstacle stops): the royal water garden's relief rows the boats into a pontoon (RoyalWaterGarden.MoorPath)
        //      with gold planks, settles the drums at their own heights and raises lotus leaves between them, instead of
        //      the boats going and two decks. A v84 PC would show the old decks where this one has boats and leaves.
        // v86 (R1057, 2026-12-12, the same pick, the carriage yard): its relief stops the giant waterwheel with its spokes
        //      clear and lets step boards down over the gap, slows the loft's hoists to 4 s at each end and makes the
        //      lifting waterwheel a noria with four buckets (YardRelief, CarriageYardEasyRules), instead of taking them
        //      away and laying a plank and two ramps. A v85 PC would show the old ramps where this one has wheels and
        //      buckets carrying pawns.
        // v87 (R1058, 2026-12-12, the same pick, the grand stair hall): its relief raises small stones into the floating
        //      stones' gaps, sinks the jump pad and raises two gold pads that throw pad to pad to CP4, and spreads the glass
        //      stones' gold over their gaps (HallRelief, StairHallEasyRules), instead of decks over the stones, the dive
        //      gaps and the glass and a ramp where the jump pad was. A v86 PC would show the old decks and ramp where this
        //      one throws pawns from pad to pad.
        // v88 (R1059, 2026-12-13, the same pick, the grand banquet hall): its relief walks the waiters from stand to stand
        //      with their trays lifted at the table, holds the cloche lifts open 6 s, stops the waltzing queens at the
        //      dais and the rostrum with gold gates over the gap, aims the small timpani at the big drum's middle, lays
        //      a wafer spiral up the chocolate fountain to the loft and holds the chandeliers 2.5 s at each end of their
        //      swing (BanquetEasyRules), instead of gangways, the king's stair and the stage stair. A v87 PC would show
        //      the old gangways and stairs where this one has the course's own things made easy.
        // v89 (R1114, 2026-12-18, Sword Fight's charged cut on the right click held): a Sword Fight input packet's held
        //      byte carries the right click held in bit 32 (RagdollNetProtocol.WriteInput), and the host charges from it
        //      instead of from the left click held on through a cut. A v88 host would drop every v89 client's packet with
        //      the right click held (it rejects held bytes over 31) and would charge from the left click.
        // v90 (R1117, 2026-12-18, a room's course): a room a player made carries the sections its manager picked, slot by
        //      slot (room data "course", the manager's ask "course", PawnRushCoursePicks), drafts among them, and every PC
        //      pins them into the round's draw. A v89 PC would ignore them and build the seed's own draw - another course.
        // v91 (R1131, 2026-12-21, the course eagle): an obstacle section's relief sends eagles along the section instead
        //      of opening its easy way; since 12-22 (not released between) each pawn's own eagle, which the host decides and
        //      sends in the course state (CFP7: each eagle's section, number, seat and what it does), and carries the pawns
        //      that take their legs. A v90 PC would open the easy way - other floors and machines - and draw no eagle.
        // v92 (R1134, 2026-12-22, big matches at 60 snapshots a second): no packet changed, but a v91 PC among v92 ones would
        //      show the others standing still at each of the host's long frames (it waits 37 ms at 60 a second whatever the
        //      host does, PlaybackDelay.RidesStops), a piece brought back to its checkpoint in steps for half a second
        //      (JumpCut), and no wall to a player who came while a rook's skill had one standing (SkillFxEvent.KeepMs).
        // v93 (R1138, 2026-12-23, the bug list's high and middle ones): the course a room draws when it plays on goes by the
        //      room's round as well (PawnRushSections.MatchSeed). A v92 PC would build another course than everyone else.
        // v94 (2026-12-23, JY-skills-graphics-ai merged): Pawn Rush skill rules and the bishop's basic skill changed (tiny, the
        //      diagonal hit, the stomp). No packet changed, but a v93 PC would predict and show other numbers than the host's.
        // v95 (R1173, 2026-12-24, the garden's drums): the eight floating drums really lean, and pieces slip on them. No packet
        //      changed, but a v94 PC would draw them level, the others' feet off them or in them, and as a host slip nobody.
        // v96 (R1177, 2026-12-24): the grand stair hall's landing has a podium and a wall across its right side, and its
        //      chandeliers fall in other places at other times (ChandelierSchedule.Landing). No packet changed, but an older PC
        //      would show pawns walking through the wall and chandeliers where none strike.
        // v96 (R1176, 2026-12-24, the grand banquet hall): its doorway is over the servery (every piece after the hall stands
        //      elsewhere), chocolate runs over the fountain's middle tiers, an organ closes the big kettledrum's side. No packet
        //      changed, but a v94 PC would build another course.
        // v97 (R1175, 2026-12-24, the carriage yard; v95 and v96 were on their own
        //      branches): the Royal Carriage Yard's sorting yard has a log pond its two timber cranes bridge with rafts, and five
        //      stamping chests in a wall of crates. No packet changed, but an older PC would build other floors and obstacles.
        // v98 (R1179, 2026-12-24): v95, both v96 and v97 each lived on a branch of its own; this is all of them together, so
        //      a test build of one of those branches does not meet it.
        // v99 (R1178, 2026-12-24): an early or middle mini-game stands in the court at the end of the obstacle section before
        //      it (SectionCourt), with no corridor between them: from there on the round stands 10 m, and later 20 m, nearer.
        //      No packet changed, but an older PC would build every section after the first somewhere else.
        // v100 (R1175, 2026-12-25): the carriage yard's second storage row and its berths stand elsewhere, and a raft coming down
        //      shoves nobody into the pond. No packet changed, but a v99 PC would build them where they were.
        // v101 (R1177, 2026-12-25): the grand stair hall's ceiling is open over its clock gate (StairHallVault). Every PC plans
        //      the eagles' way from the section as it stands, so an older PC would fly them another way out of the hall.
        // v102 (R1175, 2026-12-25): the carriage yard's berths stand 0.8 m further north and their waves run 2.5 m, and a raft
        //      coming down shoves those at the pond's edge off it. No packet changed, but a v101 PC would build them elsewhere.
        // v103 (R1177, 2026-12-25): mouldings on the stair hall's high end wall. They are drawn models the eagle's planner reads,
        //      so a v102 PC could plan another way there. No packet changed.
        // v104 (R1131 (9), 2026-12-25): the course eagle's ways (moving tops a floor only over a board of moving pieces, skinned
        //      models' walls at their size) and its flight to a pawn (searched through tight places, then through models, then
        //      straight) differ from v103's. No packet changed.
        // v105 (R1177, 2026-12-25): the stair hall's gallery has no rib at its mouth any more; the eagle's planner reads it.
        //      No packet changed.
        // v106 (R1131 (10), 2026-12-25): the fetching eagle always hovers right over its pawn's head (never beside it) and flies
        //      there straight after 2.5 s with no way found. No packet changed.
        // v107 (R1131 (11), 2026-12-25): a course eagle breaks through what stands still in its way (CourseEagleBreach: a box
        //      keeps the parts round a hole, what is drawn there is cut), a pawn far under the way gets an eagle (45 m), and the
        //      fetching eagle settles within 0.5 m over the head. No packet changed.
        // v108 (R1131 (12), 2026-12-25): the course eagle never breaks what is walked on, an eagle coming for its pawn breaks
        //      only what is drawn so it can be cut, and goes straight in only after a search found nothing. No packet changed.
        // v109 (R1131 (13), 2026-12-25): the course eagle breaks no "walk" (a roof walk) nor draws cut what is walked on, and an
        //      eagle coming for a walking pawn goes on straight past a way gone stale. No packet changed.
        // v110 (R1131 (14), 2026-12-25): the course eagle breaks only what is its section's own (never a mini-game's, its
        //      court's, a team gate or barrier), and an eagle coming for a pawn goes once the pawn is out through the exit;
        //      it breaks nothing where a picture of something walked on would stay whole. No packet changed.
        // v111 (R1178, 2026-12-25): the posts of the mini-games' name boards in the sections' courts stand beside the stations'
        //      ramps, down on the entry's floor, and no longer up on the stations' own floors, where they were in the way.
        //      No packet changed.
        // v112 (R1188, 2026-12-26): all of the above and main's own work since v94 (the bots, the Royal Chapel among the courses,
        //      schedules that start again after a leap of the clock), joined on main. No packet changed, but neither side's older builds have both.
        // v113 on main (R1120 - R1123, 2026-12-26): four more courses to pick in a room (the ice pond, the menagerie, the alchemy lab
        //      and the jewel workshop); the menagerie's section state is 43 bytes (its elephants, crocodiles, crabs and orangutans
        //      as the host has them), and a pawn may slip on a course's ice.
        // v113, v114 on develop alone (2026-12-26): R1191 the grand stair hall dressed for the queen's reception (StairHallRegalia:
        //      pictures only, but the course eagle's planner reads them); R1192 the passages after the mini-games lead into the next
        //      course (SectionPassage: pictures but for two wall ends beside the door frame before the king's cabinet, 3-5).
        // v115 (2026-12-26): the two above joined on develop. No packet changed, but neither side's older builds have both.
        // v116 on main (R1194, 2026-12-27): fifteen courses the same on the host and on every other PC. Section state: the royal garden's
        //      drums (0 -> 16 bytes), the knight stables (11 -> 16); the same size but read another way: the stables' training knights, the
        //      banquet hall's loose chandeliers, the portrait gallery's doors and seesaw, the wardrobe's doors. Two new hit sounds (10, 11).
        // v117 on develop alone (2026-12-27): v115 and v116 joined on develop. No packet changed, but neither side's older builds have both.
        // v117 on main (R1197, 2026-12-27): a room random matching made says which of four parts of the rooms it is in ("part"), and once
        //      Steam's answer is nearly full (ManyRooms) the next search asks for one part: a room of a build without it would not
        //      be found. And a build without the test switch offers no 폰 러쉬 개선판 (GameModes.FunOffered). No packet changed.
        // v118 (R1200, 2026-12-27): the course state is CFP8 - where each eagle coming for its pawn is, so that every PC draws the
        //      host's, whose legs are the ones taken; an older build would drop every such state. And the host's finds its way
        //      past what moves, and out of something's room, where it found none.
        // v118 on develop (2026-12-27), not the same: v115 and v117 joined there. No packet changed, but neither side's older
        //      builds have both.
        // v119 on develop (R1202, 2026-12-27): the royal wardrobe's two lanes meet between the chests: other hat boxes and scepters, two more
        //      checkpoints, and its section state is 2 bytes longer (the tray's scent bottles).
        // v120 on develop (R1203, 2026-12-27): the grand stair hall in its own picture (R1197) and the queen's reception made one, with
        //      no railing on the way: what the course eagle's planner reads of the hall changed. No packet changed.
        // v121 on develop (2026-12-27): main's v118 and develop's v120 joined. Nothing else changed, but neither side's builds have both.
        // v119 on main (R1209, 2026-12-27): the carriage yard's start gate opens and its carriages set off on the match's start, not 3 s
        //      after it (nothing on the wire changes; each PC works the gate out by itself): a v118 PC would see it shut while
        //      the host's pawns run through.
        // v122 on develop (2026-12-28): main's v119 (with the grab made anew, R1155, and the whole match's voice, R1193) and
        //      develop's v121 joined. Nothing else changed, but neither side's builds have both.
        // v122 on main (R1214, 2026-12-28), not the same: the manager of a room a player made changes its mode and size
        //      while it waits (room data "mode", "size"; asks "mode", "size"). An older PC keeps the entrance screen of the
        //      mode it came in with, and an older host answers neither ask.
        // v123 on main (2026-12-28; first the build branch claude/project-thread-kg8dds): main's v119, develop's v121 and the room's
        //      v122 joined, with the course veil (R1217), the emote wheel (R1220) and the bots' hitches (R1216). Nothing else changed.
        // v124 on develop (2026-12-28): main's v123 and develop's v122 joined. Nothing else changed, but neither side's builds have both.
        // v125 on main (R1227, 2026-12-29): the rook's built wall follows the floor up and down a slope. No packet changed, but
        //      every PC measures the floor for itself: an older one would show a level wall where the host's solid one climbs.
        //      And (the same day, before v125 left that PC) the match's and the yard's inputs carry the mouse wheel, one byte
        //      each: a client's bishop lets its rope out and takes it in. An older host would refuse every input.
        // v126 (2026-12-29): main's v125 and develop's v124 joined. Nothing else changed, but neither side's builds have both.
        // v127 (R1122, 2026-12-30): the royal alchemy lab came in from seoungtest with its level of 12-29 and 12-30 (the open
        //      flask, the exit spout, the fire wall, the froth's reach) and its models. No packet changed, but every PC builds
        //      the course and runs its devices for itself: an older one would show another lab than the host's.
        // v128 on main (R1234, 2026-12-30): the round's relief and its gather pad are settled (PawnRushRules), so a room's rules number
        //      0 means the pad now: an older PC reads it as a gate that opens on the clear. The jewel workshop's falls also wait
        //      1.5 s, and the carriage yard's last gate swings wide open by itself. No packet changed.
        // v128 on develop (R1235, 2026-12-30): main's v127 and develop's v126 joined, the capstan's speed and turns, and the gather pad
        //      that waits for the whole team. No packet changed, but every PC counts the pad and the turns for itself.
        // v129 on develop (R1233, 2026-12-30): the royal observatory's telescope has a cover, two bytes more in the course state.
        // v130 (2026-12-31): main's v128 and develop's v129 joined. Nothing else changed, but neither side's builds have both.
        // v129 (R1250): the bishop's rope is a real rope. v130 (R1251): the bishop's prayer. v131 (R1253, R1215): the knight's two new
        //      skills; the throne rooms. v132 (R1252): the queen's greatsword. Each was one work branch's own number.
        // v140 (R1257, 2026-12-30): 폰 러쉬 추가판 with all of those together, and what came after them: a room's mode "pawnrush_plus" and
        //      its "plus", the loadout's packet longer, new packets and new moments. Kept well clear of the branches' own numbers, so
        //      a build of one of them and this one never meet.
        // v141 (R1259, 2026-12-31): what the room does for a pawn far behind (bits 17-18 of its rules number) and the moment it is
        //      fetched to the throne room (SkillFxKind.SeventhRank with a count of 2).
        // v142 (R1259, 2026-12-31): two sizes of help for those behind: SeventhRank's count 3 is the small one, GiantPawn's count 30 what a
        //      pawn on the 7th rank ran over or shrugged off. The room's bits 17-18 mean something else now (0: it runs by itself).
        // v143 (R1260, 2026-12-31): the rook's blocks are 1.2 m wide (their cells mean other places) and carry one bit more: their rook has
        //      given them their weight.
        // v144 (R1251, 2026-12-31): the bishop's alms, wheel, stake and ban: skill numbers 211 to 214 in a loadout, and their things and
        //      moments in the prayer's packets.
        // v145 (R1252, 2026-12-31): the queen's greatsword combo planned anew: its moments mean other things (QueenBladeFx, Chain).
        // v146 (R1257, 2026-12-31): this branch's v145 and main's v130 joined. Nothing else changed, but neither side's builds have both.
        // v147 (R1252, 2026-12-31): the queen's combo has five blows (the great crown between the clap and the last one), and other times.
        //      In it too, before any build had this number (R1257, 2027-01-01): 팀원 방해 막기's jelly, whose slip (S3Slip) has a count of 8 for
        //      a push on foot, 7 for a dive; the knight's low vault and quick dance (R1253: KnightRush counts 40 to 47); and main's
        //      35fe2db8e (the camera, the emote wheel's look).
        // v129 on seoungtest only (R1229, 2026-12-30): main's v128 joined with the branch's own v126 (2026-12-29, another build than
        //      main's v126): Sword Fight's reworked version (SwordVariant.Trio, a developer's switch) sends each piece's third
        //      skill after the collapsed floor of its state packet (SwordWire: the sixth header byte's bit 2) and raises
        //      moments an older build has no name for; an older PC would drop every such state. A packet with no third skill
        //      in it - every packet of the user's fixed version - is byte for byte what it was. When this joins main, take a
        //      number main has not used. (v131: it is no developer's switch any more.)
        // v130 on seoungtest only (R1260, 2026-12-30; built as v123 on the branch of R1223, a number main then used for another
        //      build): the public room list. A room a player made can stand on it (room data "listed", "title", "count",
        //      "boss", "busy", "near", "beat" while it waits; the ask "list"), its door stays open while its match runs, and bots
        //      give their seats to people who come in: an older host taking such a room over would shut it and turn them away.
        //      When this joins main, take a number main has not used.
        // v131 on seoungtest only (R1229, 2027-01-01): every Sword Fight match plays the reworked version (SwordVariant.Trio); the
        //      fixed version of R1025 (number 3) is gone and a match text that names it is refused. No packet changed, but an older
        //      host's match would be one this build cannot play. When this joins main, take a number main has not used.
        // v132 on seoungtest only (2027-01-01; R1028, R1029, R1033, R1038): Sword Fight's ultimates evened out and drawn again. No
        //      packet changed, but the bishop's raises a moment an older build has no picture for (the holes his chains come out
        //      of), the king's takes teammates along (an older build would lay his road without their places on it), and
        //      the numbers every PC works out for itself are others. When this joins main, take a number main has not used.
        // v133 on seoungtest only (2027-01-01, R1030): Sword Fight's queen has another ultimate, 체크메이트 일섬 (skill 183 then, in
        //      place of 여왕 강림, 123). No packet changed, but an older build knows no such skill. When this joins main, take a
        //      number main has not used.
        // v134 on seoungtest only (2027-01-01): Sword Fight's match text can name a third skill as what made a fall (SwordCause.Third,
        //      10). An older build refuses such a text and would stop following the match. When this joins main, take a number main
        //      has not used.
        // v148 on seoungtest (2027-01-01): the meeting's v147 (main's v130 and 폰 러쉬 추가판) and seoungtest's v134 joined. 체크메이트 일섬 is
        //      skill 231 now: 183 is the bishop's prayer. The v129 to v134 above are other builds than main's and the branches' own.
        public const string Protocol = "chessfight.dua0731.network.v148";
        // The Steam App ID this project runs under until it has one of its own: Valve's public test app (Spacewar),
        // the same number as the project root's steam_appid.txt. A real App ID changes both (and see EnsureAppId).
        public const uint DevAppId = 480;
        // Which build made a lobby. Two builds of the same protocol can still
        // disagree on game rules, so rooms and parties only admit the same build.
        public string Build { get; }
        // Release rule M6: public matches are people only. Development builds
        // keep bots everywhere, because there are not twelve testers.
        public bool AllowPublicBots { get; }
        public ulong Self { get; private set; }
        public ulong Party { get; private set; }
        public ulong Match { get; private set; }
        public ulong Host { get; private set; }
        public bool Online { get; private set; }
        public bool Searching { get; private set; }
        public bool Started
        {
            get { return started; }
            private set { if (value && !started) { StartedHere = Time.realtimeSinceStartup; ManagedStart = IsManager && StartAt == 0; } started = value; }
        }
        bool started;
        // R1134: when this PC saw the match start (Time.realtimeSinceStartup). A room that opens again (R1048) keeps its number,
        // so what reached this PC before that is another match's: the match's link leaves it.
        public float StartedHere { get; private set; }
        // R1149: this PC managed the room as this match began, before its go (not one that came back into it, or was handed the room).
        public bool ManagedStart { get; private set; }
        public bool IsHost => Match != 0 && Host == Self;
        // R533 (user 11-10, rule 4: "게임 관리 권한이 있는 방장 PC와 … 물리연산을 담당하는 PC를 구분"): the room's manager -
        // who may start it, put a player out of it and hand the role on - is no longer its host. The host is the PC
        // that simulates: the best one in the room, moved without anybody's say (HostElection). The manager is a
        // person: whoever made the room, until they hand the role over or leave (then the player seated longest).
        // The room carries it ("manager"). Only the host can write the room, so a manager that does not host asks
        // the host for what it wants (Ask), the way a party asks for its seats.
        public ulong Manager { get; private set; }
        public bool IsManager => Match != 0 && Manager != 0 && Manager == Self;
        // Bots the party leader takes into the queue. They occupy team slots of
        // the party's own team exactly like absent members would.
        public int PartyBots { get; private set; }
        public int MaxPartyBots => Math.Max(0, TeamReservations.TeamSize - (Party == 0 ? 1 : Members(Party).Count));
        public int RoomBots => reservations.Bots;
        // A private test room starts at two pawns; a public room only at twelve.
        public bool PrivateRoom => privateRoom;
        public bool IsLeader => Party != 0 && Owner(Party) == Self;
        public ulong PartyLeader => Owner(Party);
        public bool BotsBlockPublicMatch => !AllowPublicBots && PartyBots > 0;
        // R503 [4]: the waiting room is ours to run: we host it, Steam has moved the room to us, and we have read
        // the reservations we took over with it. A host the room had just been handed to (R159) could start it or
        // add bots before that: every write to the room failed without a word (only the owner writes), so it went
        // into the match alone while everyone else stayed in the waiting room, or rebuilt the roster from nothing.
        bool RunsRoom => IsHost && !Started && Owner(Match) == Self && !adoptReservations;
        // This host has the room's books: it owns the room and has read the reservations that came with it.
        bool HoldsBooks => IsHost && Owner(Match) == Self && !adoptReservations;
        // R533: the waiting room is this player's to manage. A manager that also hosts waits for the room as before
        // (RunsRoom); one that does not asks the host, which answers once the room is its own.
        bool ManagesRoom => IsManager && !Started && (IsHost ? RunsRoom : Data(Match, "phase") == "waiting");
        public bool CanUseRoomBots => ManagesRoom && (privateRoom || AllowPublicBots);
        // One more filler bot from the entrance screen while the room fills.
        public bool CanAddRoomBot => CanUseRoomBots && Roster.ContainsKey(Self) && TeamCount(0) + TeamCount(1) < 12;
        public bool CanEditTestBots => ManagesRoom && privateRoom && Roster.ContainsKey(Self);
        public bool CanClearRoomBots => ManagesRoom && TestBots(0) + TestBots(1) > 0;
        // The manager's "게임 시작". On the host the room's own books decide (HostCanStart); a manager elsewhere reads
        // the same from what the room shows everyone (SeesRoomReady).
        // R1214: not while the room is still to take the mode or the size this manager just picked (SendAsk drops an ask done).
        public bool CanStartGame => IsManager && !asks.Exists(a => a.Op == "mode" || a.Op == "size") && (IsHost ? HostCanStart : SeesRoomReady);
        // R644: the waiting room's owner is a PC that has gone silent and Steam has not taken it out of the room yet:
        // the next PC already hosts, but nothing can be written to the room (no start, no new seats) until Steam does.
        // The entrance screen says so; a start asked meanwhile still happens if the room comes in time (R503 [4]).
        // Or the room is on its way to a new host for longer than a moment (Steam is slow to move it).
        public bool RoomHeld => Match != 0 && !Started && (ghost != 0 || (ownerAwaySince >= 0 && Time.realtimeSinceStartup - ownerAwaySince >= RoomHeldAfter));
        public const float RoomHeldAfter = 3f;
        public const string RoomHeldMessage = "방을 옮기는 중이에요. 시작과 입장은 잠시 뒤에 할 수 있어요.";
        // R1235 (user 12-30: "방에서 물리담당 표시 없애기(제출판은 표시 없음)"): a room says nothing of which PC runs the physics, in any
        // build; a running match of the team's builds still does.
        public bool TellsHost => SteamEdition.TellsHost && Started;
        string hostNote = "";   // the last line of a match that told it: Note keeps it out of the room before and after that match
        // R644: the waiting room's host number (every change of its host raises it), for tests and the log.
        public int WaitingEpoch => wepoch;
        // R1048: and nobody in a room opened again still on the last match's result (EveryoneBack).
        // R1150: nor while someone who has called its matching off is on its way out (SteamSession.Leave.cs).
        bool HostCanStart => RunsRoom && reservations.Groups.All(g => g.Committed) && SeatingJoiners == 0 && !HoldingUnlistedSeat && EveryoneBack && !HoldingLeavers &&
            (privateRoom ? Roster.Count >= 2 && (spectators.Count == 0 || SpectatingAllowed) : reservations.Ready || CanStartEarly);
        // What every PC can see of a waiting room: the seats reserved a team (free0 / free1) and who has arrived (the
        // roster lists only those). Ready when everyone reserved is in and the sizes allow a start.
        bool SeesRoomReady
        {
            get
            {
                if (Match == 0 || Started || Data(Match, "phase") != "waiting" || !Roster.ContainsKey(Self)) return false;
                int used0 = TeamCount(0), used1 = TeamCount(1);
                int in0 = Roster.Values.Count(p => p.Team == 0), in1 = Roster.Count - in0;
                if (in0 != used0 || in1 != used1 || SeatingJoiners > 0 || !EveryoneBack) return false;
                return privateRoom ? Roster.Count >= 2 && (Spectators.Count == 0 || SpectatingAllowed)
                     : used0 + used1 == 2 * RoomSize || (EarlyStartMode && used0 >= MinTeamToStart && used0 == used1);
            }
        }
        // R525 (user 11-09 build test: "10초 안에 전부 들어와서 시작해도 방장PC만 시작되고 나머지는 튕김"): players in the
        // room whose seat request the host has not answered yet - they have just come in, or their request went
        // unanswered while the room was being handed to its best PC (only the owner grants seats) - for up to JoinGrace
        // each. The start closes the room, so it used to throw them out ("파티 전체가 들어갈 자리가 없습니다" or, 28 s
        // later, "입장 승인이 시간 초과되었습니다") although they stood in the room on every screen; a six-player
        // simulation with Steam's owner change taking a second did exactly that. A player that never asks holds it once.
        public const float JoinGrace = 8f;
        public int SeatingJoiners
        {
            get
            {
                if (Match == 0 || Started) return 0;
                // R533: the host counts them and tells the room ("seating"), so a manager on another PC sees them too.
                if (!HoldsBooks) return ParseInt(Data(Match, "seating"));
                // (R1223: a public room's bots make room for them.)
                if (reservations.Count - (RoomListed ? reservations.Bots : 0) >= 2 * reservations.Size) return 0;
                float now = Time.realtimeSinceStartup;
                return unseatedSince.Values.Count(since => now - since < JoinGrace);
            }
        }
        // R148: a public 폰 러쉬 room's host may start it short of twelve - three or more a side, the sides even.
        // R149: a 소드 파이트 room too (its prototype is played three against three). JY-sword-rework: in any version.
        public bool EarlyStartMode => !privateRoom && Match != 0 && (GameModes.PawnRush((MatchMode ?? PartyMode)?.Key)
                                                                    || GameModes.Sword((MatchMode ?? PartyMode)?.Key));
        public bool CanStartEarly => EarlyStartMode && reservations.ReadyEarlyFrom(MinTeamToStart);
        // R693 (the user 2026-11-17: random matching stays on the lobby screen, so nobody is shown a room to start): a
        // public room starts by itself. Twelve start at once, as before; short of twelve it starts as soon as it is
        // QuickStartSeconds old and its sides are even and large enough (CanStartEarly - what the manager's "게임
        // 시작" needed), with nobody still being seated. The room's age is its own ("born", Steam's clock), so the
        // next PC to host a waiting room counts on from the same moment.
        // R962: the minute's start is gone. A room matchmaking made seats the size its players picked (MatchFormat) and
        // starts the moment it is full, however old it is; short of full it waits.
        // R694 (the user 2026-11-17, "방 생성": the room's players change sides, a full side is left through a
        // spectator's seat, the manager moves players): a room a player made has SpectatorSeats seats beside its
        // twelve. A spectator is in the room but not on its roster; the host keeps who they are and the room says so
        // ("spec"). Until spectators can watch a match, a room with one in a spectator's seat does not start.
        public const int SpectatorSeats = MatchFormat.SpectatorSeats;
        // R695: a party Steam failed to make is tried again after PartyRetryFirst seconds, then twice as long each time.
        public const float PartyRetryFirst = 3f, PartyRetryMax = 30f;
        float partyRetryAt = -1, partyRetryWait = PartyRetryFirst;
        readonly List<ulong> spectators = new List<ulong>();
        readonly Dictionary<ulong, float> spectatorSince = new Dictionary<ulong, float>();
        // R697: from the start on the room's word is the list (the host only strikes those who leave), so a PC that
        // takes the match over needs no book of its own.
        public IReadOnlyList<ulong> Spectators => Match == 0 ? NoSpectators : !Started && HoldsBooks ? spectators : SpectatorIds(Match);
        // R697 (the user 2026-11-17: "3단계 진행" - the spectators' seats watch the match): only Pawn Rush sends its
        // match to spectators so far; another mode's room still starts only with its spectators' seats empty.
        public bool SpectatingAllowed => GameModes.PawnRush((MatchMode ?? PartyMode)?.Key);
        static readonly List<ulong> NoSpectators = new List<ulong>();
        public bool IsSpectator(ulong id) => id != 0 && Spectators.Contains(id);
        static List<ulong> SpectatorIds(ulong lobby) => SpectatorList(lobby, "spec");
        // R1052: the spectators a running match started with (room data "watchers", written with "starters"): one whose
        // game crashed or was closed comes back to watch, as a starter comes back to play, while the match is undecided.
        static List<ulong> WatcherIds(ulong lobby) => SpectatorList(lobby, "watchers");
        static List<ulong> SpectatorList(ulong lobby, string key)
        {
            var ids = new List<ulong>();
            foreach (string part in Data(lobby, key).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                if (ids.Count < SpectatorSeats && ulong.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out ulong id) && id != 0 && !ids.Contains(id)) ids.Add(id);
            return ids;
        }
        static string SpectatorText(IEnumerable<ulong> ids) => string.Join(",", ids.Select(x => x.ToString(CultureInfo.InvariantCulture)));
        // Where a player sits in the room: 0 or 1 a side, 2 a spectator's seat, -1 nowhere.
        public const int SpectatorSeat = 2;
        // R703 (the user 2026-11-17: five ways for the round's flow, "방장 권한으로 켜고 끌 수 있게"): the flow rules
        // of a room a player made (PawnRushRules, one number in room data "rules"), the manager's to set before the
        // start. Every PC reads them from the room when the match begins; a room found by random matching has none.
        // R1183: read only there, too: the owner of a random room writes its data, and could pick the course and rules of a ranked match.
        public int RoomRules => Match == 0 || !privateRoom ? 0 : PawnRushRules.Decode(ParseInt(Data(Match, "rules"))).Encode();
        // R1257: the room's word on 폰 러쉬 추가판 (PawnRushPlus), written with its mode (room data "plus"), so every PC of the
        // match plays the same (SteamPawnRushLink sets it as the match loads): 1 on, 0 off, -1 the room says nothing.
        public int RoomPlus
        {
            get
            {
                string v = Match == 0 ? "" : Data(Match, "plus");
                return v == "1" ? 1 : v == "0" ? 0 : -1;
            }
        }
        // R1117 (the user 2026-12-18: "방생성에서 현재 있는 모든 코스 맵이랑 미니게임을 선택 할 수 있게 해줘서 그게 실제로
        // 나오게 해"): the sections the room plays, slot by slot (PawnRushCoursePicks, one number in room data "course",
        // the manager's ask "course"), set with the rules before the start; every PC pins them into the round's draw.
        // A room found by random matching has none: every slot drawn from the seed.
        public int RoomCourse => Match == 0 || !privateRoom ? 0 : PawnRushCoursePicks.Clean(ParseInt(Data(Match, "course")));
        // R1257: what the started round plays, on every PC and its entrance screen alike: in 폰 러쉬 추가판 an ending nobody picked is
        // one of the new throne rooms, drawn from the round's seed.
        public int PlayedCourse => GameModes.PawnRushPlusMode(MatchMode?.Key) ? PawnRushPlus.DrawnEnding(RoomCourse, PawnRushSections.MatchSeed(Match, RoomRound)) : RoomCourse;
        public void SetCourse(int packed)
        {
            if (!CanSetRules) return;
            if (IsHost && Owner(Match) == Self) SetCourseNow(packed); else Ask("course", 0, packed);
        }
        void SetCourseNow(int packed)
        {
            if (!RunsRoom || !privateRoom || Started) return;
            SetChanged("course", PawnRushCoursePicks.Clean(packed).ToString(CultureInfo.InvariantCulture));
        }
        // R1124 follow-up (the user 2026-12-20: "방 생성에서 방 설정 누르면 봇 성격 고르는 걸로 해서 만들어"): the play type and
        // level of the room's bots, seat by seat (BotSeatPicks, room data "botpicks", the manager's asks "bottype" /
        // "botlevel" with the seat as target), set before the start as the rules are; the physics host's bot brains read
        // them as the match starts. A room found by random matching has none. No protocol change: a PC that does not know
        // them ignores the ask and the key, and its bots are drawn as before - nothing else in the match differs.
        public string RoomBotPicks => Match == 0 || !privateRoom ? "" : BotSeatPicks.Clean(Data(Match, "botpicks"));
        public void SetBotPick(int seat, bool level, int value)
        {
            if (!CanSetRules || seat < 0 || seat > BotSeatPicks.AllSeats) return;
            if (IsHost && Owner(Match) == Self) SetBotPickNow(seat, level, value); else Ask(level ? "botlevel" : "bottype", (ulong)seat, value);
        }
        void SetBotPickNow(int seat, bool level, int value)
        {
            if (!RunsRoom || !privateRoom || Started || seat < 0 || seat > BotSeatPicks.AllSeats) return;
            SetChanged("botpicks", BotSeatPicks.With(RoomBotPicks, seat, level, value));
        }
        public bool CanSetRules => RoomSeats && IsManager;
        public void SetRules(int packed)
        {
            if (!CanSetRules) return;
            if (IsHost && Owner(Match) == Self) SetRulesNow(packed); else Ask("rules", 0, packed);
        }
        void SetRulesNow(int packed)
        {
            if (!RunsRoom || !privateRoom || Started) return;
            SetChanged("rules", PawnRushRules.Decode(packed).Encode().ToString(CultureInfo.InvariantCulture));
        }
        // R1214 (dy 2026-12-27 and 12-28: the mode, and the players a side, changed in the room that is there instead of making
        // another and handing its number round again): the room's "mode" and "size", the manager's to change before the start
        // (asks "mode" with GameModes.RoomModes' place, "size"). Every PC reads both live from the room. Everybody stays in
        // it: a smaller size sends bots away first, then people to the other side or a spectator's seat
        // (TeamReservations.Resize). A mode keeps the size; the course and rules are kept for when 폰 러쉬 is back.
        public bool CanSetRoomMode => CanSetRules && ManagesRoom;
        public void SetRoomMode(string key)
        {
            int at = Array.FindIndex(GameModes.RoomModes, m => m.Key == key);
            if (!CanSetRoomMode || at < 0 || GameModes.Find(key) == null || MatchMode?.Key == key) return;
            if (IsHost) SetRoomModeNow(at); else Ask("mode", 0, at);
        }
        void SetRoomModeNow(int at)
        {
            if (!RunsRoom || !privateRoom || Started || at < 0 || at >= GameModes.RoomModes.Length) return;
            string key = GameModes.RoomModes[at].Key, before = MatchMode?.Key;
            if (GameModes.Find(key) == null || key == before) return;
            // A bot's type is a number that means another type in the other game; its level means the same.
            if (GameModes.Sword(key) != GameModes.Sword(before)) SetChanged("botpicks", BotSeatPicks.With(RoomBotPicks, BotSeatPicks.AllSeats, false, BotSeatPicks.Random));
            Set(Match, "mode", key);
            SetChanged("plus", GameModes.PawnRushPlusMode(key) ? "1" : "0");
            Diagnose($"방 모드 바뀜: {before} → {key}");
        }
        public bool CanSetRoomSize(int size)
        {
            if (!CanSetRules || !ManagesRoom || !MatchFormat.Allowed(size, false) || size == RoomSize) return false;
            if (size > RoomSize) return true;
            // Nobody is moved while someone is still on the way to a seat: their party's request names the seats it was given.
            if (SeatingJoiners > 0 || !SeatsSettled) return false;
            return Roster.Keys.Count(id => !BotIdentity.IsBot(id)) <= 2 * size + SeatsFree(SpectatorSeat);
        }
        bool SeatsSettled => HoldsBooks ? reservations.Groups.All(g => g.Committed) : Roster.Count == TeamCount(0) + TeamCount(1);
        public void SetRoomSize(int size)
        {
            if (!CanSetRoomSize(size)) return;
            if (IsHost) SetRoomSizeNow(size); else Ask("size", 0, size);
        }
        void SetRoomSizeNow(int size)
        {
            if (!RunsRoom || !privateRoom || Started || !MatchFormat.Allowed(size, false) || size == reservations.Size) return;
            if (size < reservations.Size && (SeatingJoiners > 0 || !SeatsSettled)) return;
            int before = reservations.Size;
            if (!reservations.Resize(size, SpectatorSeats - spectators.Count, Manager, out var watching)) return;
            spectators.AddRange(watching);
            Set(Match, "size", MatchFormat.Format(size));
            PublishRoster();
            PublishSpectators();
            PublishReservations(false);
            Diagnose($"방 인원 바뀜: {before} 대 {before} → {size} 대 {size}, 관전석으로 {watching.Count}명");
        }
        // What the room was when this PC last looked, so that a change says so for a few seconds on everyone's screen.
        ulong shownRoom;
        string shownMode = "";
        int shownSize;
        void NoteRoomChange()
        {
            if (!privateRoom || Started || Match == 0 || Data(Match, "mode") == "") return;
            string mode = MatchMode.Key;
            int size = RoomSize;
            if (shownRoom == Match && (mode != shownMode || size != shownSize))
            {
                Note = mode != shownMode ? Loc.F("게임 모드 변경: {0}", Loc.T(MatchMode.Name)) : Loc.F("인원 변경: {0} 대 {0}", size);
                noteUntil = Time.realtimeSinceStartup + 6;
            }
            shownRoom = Match; shownMode = mode; shownSize = size;
        }
        public int SeatOf(ulong id) => Roster.TryGetValue(id, out var p) ? (p.Team == 0 ? 0 : 1) : IsSpectator(id) ? SpectatorSeat : -1;
        public int SeatsFree(int seat) => seat == SpectatorSeat ? SpectatorSeats - Spectators.Count
                                        : seat == 0 || seat == 1 ? RoomSize - TeamCount(seat) : 0;
        bool RoomSeats => privateRoom && Match != 0 && !Started;
        // A player's own move: to a free seat on either side or among the spectators.
        public bool CanTakeSeat(int seat) => RoomSeats && SeatOf(Self) >= 0 && SeatOf(Self) != seat && SeatsFree(seat) > 0;
        public void TakeSeat(int seat)
        {
            if (!CanTakeSeat(seat)) return;
            if (IsHost && Owner(Match) == Self) SeatNow(Self, seat); else Ask("seat", Self, seat);
        }
        // The manager's "옮기기": a player goes to the other side, or to a spectator's seat when that side is full; a
        // spectator to the smaller side. -1: nowhere to go.
        public int MoveTarget(ulong id)
        {
            int from = SeatOf(id);
            if (from < 0) return -1;
            if (from == SpectatorSeat)
            {
                int first = TeamCount(0) <= TeamCount(1) ? 0 : 1;
                return SeatsFree(first) > 0 ? first : SeatsFree(1 - first) > 0 ? 1 - first : -1;
            }
            return SeatsFree(1 - from) > 0 ? 1 - from : SeatsFree(SpectatorSeat) > 0 ? SpectatorSeat : -1;
        }
        public bool CanMovePlayer(ulong id) => RoomSeats && IsManager && id != Self && !BotIdentity.IsBot(id) && MoveTarget(id) >= 0;
        public void MovePlayer(ulong id)
        {
            if (!CanMovePlayer(id)) return;
            int seat = MoveTarget(id);
            if (IsHost && Owner(Match) == Self) SeatNow(id, seat); else Ask("move", id, seat);
        }
        // The host moves a player (its own word, or the manager's).
        void SeatNow(ulong id, int seat)
        {
            if (!RunsRoom || !privateRoom || Started || BotIdentity.IsBot(id) || seat < 0 || seat > SpectatorSeat) return;
            bool spectating = spectators.Contains(id);
            if (!spectating && reservations.Find(id) == null) return;
            float now = Time.realtimeSinceStartup;
            if (seat == SpectatorSeat)
            {
                if (spectating || spectators.Count >= SpectatorSeats || !reservations.Unseat(id)) return;
                spectators.Add(id);
            }
            else if (spectating)
            {
                if (!reservations.Seat(id, seat, now)) return;
                spectators.Remove(id); spectatorSince.Remove(id);
            }
            else if (!reservations.Move(id, seat)) return;
            Diagnose($"자리 옮김: {Who(id)} → {(seat == SpectatorSeat ? "관전석" : seat == 0 ? "백팀" : "흑팀")}");
            PublishRoster();
            PublishSpectators();
            PublishReservations(false);
        }
        void PublishSpectators() => SetChanged("spec", string.Join(",", spectators.Select(x => x.ToString(CultureInfo.InvariantCulture))));
        // A spectator that left the room gives up its seat (one seated before it arrived has the usual 25 s to come).
        void KeepSpectators(HashSet<ulong> present, float now)
        {
            foreach (ulong id in spectators) if (present.Contains(id)) spectatorSince.Remove(id);
            spectators.RemoveAll(id => !present.Contains(id) && (!spectatorSince.TryGetValue(id, out float since) || now - since > 25f));
            PublishSpectators();
        }
        // A party that fits no single side of a room a player made is seated apart, each on the side with more room,
        // and past twelve in the spectators' seats. Asked again once done, it is done.
        bool SeatApart(ulong sender, Request request, float now)
        {
            var members = request.members;
            if (!TeamReservations.ValidRequest(sender, request.party, request.ticket, members) || members.Any(BotIdentity.IsBot)
                || reservations.CoolingDown(sender, now)) return false;
            int placed = members.Count(id => reservations.Find(id) != null || spectators.Contains(id));
            if (placed == members.Length) return true;
            if (placed > 0) return false;
            // R1223: nobody who comes into a public room is put among the spectators; its bots make room.
            int free = 2 * reservations.Size - reservations.Used(0) - reservations.Used(1) + SpectatorSeats - spectators.Count;
            if (RoomListed ? !reservations.GiveWay(members.Length) : members.Length > free) return false;
            var present = PresentNow();
            foreach (ulong id in members)
            {
                int team = reservations.Used(0) <= reservations.Used(1) ? 0 : 1;
                if (reservations.Used(team) >= reservations.Size) team = 1 - team;
                if (reservations.Seat(id, team, now, present.Contains(id))) continue;
                spectators.Add(id); spectatorSince[id] = now;
            }
            Diagnose($"파티를 나눠 앉힘: {Who(sender)} 님 파티 {members.Length}명");
            PublishSpectators();
            return true;
        }
        public double RoomAge
        {
            get
            {
                if (Match == 0) return 0;
                return long.TryParse(Data(Match, "born"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long born) && born > 0
                    ? Math.Max(0, ServerNow() - born) : 0;
            }
        }
        // R525 (user 11-09 build test, 3: "1대1로도 테스트 가능하도록 임시 조치"): a development build's host may start a public
        // room from one a side (the sides still even); a release build keeps three (TeamReservations.MinTeamToStart).
        // The same switch that lets development builds take bots into public rooms (M6), so nothing has to be undone.
        // R540: the game passes that switch as true in every build for now (NetworkRuntime.TestRulesInEveryBuild).
        public int MinTeamToStart => AllowPublicBots ? 1 : TeamReservations.MinTeamToStart;
        // Seats reserved a team in the waiting room, players still on their way included. The host counts its
        // reservations; everyone else reads what the room says is left of six (free0 / free1) - before R533 a PC
        // that did not host read 0 here, and its entrance screen said "0 대 0".
        public int TeamCount(int team) => HoldsBooks ? reservations.Used(team) : WaitingUsed(team);
        int WaitingUsed(int team) =>
            Match == 0 || Started || team < 0 || team > 1 || Data(Match, "free" + team) == "" ? 0
            : Math.Max(0, RoomSize - ParseInt(Data(Match, "free" + team)));
        // The room's own filler bots on a team (not a party's): their numbers start past a party's own bots.
        public int TestBots(int team) => HoldsBooks ? reservations.FillerBots(team)
            : Roster.Values.Count(p => p.Team == team && BotIdentity.IsBot(p.Id) && BotIdentity.Index(p.Id) >= BotIdentity.MaxPerParty);
        public bool CanAddTestBot(int team) => CanEditTestBots && team >= 0 && team <= 1 && TeamCount(team) < RoomSize;   // R1009: the room's seats
        public bool Busy => pending || Searching || Match != 0 || Route(Party) != "idle";
        // The mode the party queues for. Everyone in the party reads it from the
        // party lobby; only the leader writes it (SetMode).
        public GameModeInfo PartyMode => GameModes.Resolve(Data(Party, "mode"));
        // The mode of the match room we are in, which is the host's choice. A room
        // joined by its number keeps its own mode whatever the party had picked.
        public GameModeInfo MatchMode => Match == 0 ? null : GameModes.Resolve(Data(Match, "mode"));
        // R962: how many a side the party queues for (MatchFormat). Everyone in the party reads it from the party
        // lobby; only the leader writes it (SetSize). Never fewer than the party has members, its bots counted.
        public int PartySize => MatchFormat.For(Data(Party, "size"), (Party == 0 ? 1 : Members(Party).Count) + PartyBots, AllowPublicBots, DefaultMatchSize);
        // What a party this PC makes queues for until its leader picks (a test sets it before the party is made).
        public int DefaultMatchSize = MatchFormat.Default;
        public int[] MatchSizes => MatchFormat.Sizes(AllowPublicBots);
        // The seats a side of the room we are in: what its players picked for a room matchmaking made, what its maker
        // picked for a room a player made (R1009; TeamSize before), TeamSize for one that does not say.
        public int RoomSize => Match == 0 ? TeamReservations.TeamSize : MatchFormat.Room(Data(Match, "size"));
        // For a screen that counts seats: the room's size once there is a room, the party's pick while it searches.
        public int QueueSize => Match != 0 ? RoomSize : PartySize;
        // A player back inside the match it left, waiting for the host to give it its seat again (Rejoin).
        public bool JoiningLive => Match != 0 && !Started && Live(Match);
        // Players of this started match who are away right now: they started it, left, and may still come back
        // (the room's free0 / free1 after the start, Starters.Away).
        public int Away => Match == 0 || !Started ? 0 : ParseInt(Data(Match, "free0")) + ParseInt(Data(Match, "free1"));
        // Someone else in the party is still playing a started match it stayed in
        // (party member data "match"). The party queues again once they are back.
        public bool PartyStillPlaying =>
            Party != 0 && PartyMembers.Any(id => id != Self && MemberData(Party, id, "match") != "");
        public const string PartyPlayingMessage = "파티원이 아직 경기 중입니다. 경기가 끝나고 돌아오면 다시 시작하세요.";
        // A member that left the party's started match early, waiting in the lobby
        // for the others (R60).
        public bool WaitingForParty => !IsLeader && cancelledFollower && Match == 0 && ulong.TryParse(Route(Party), out _);
        public string Status { get; private set; } = Loc.T("Steam 연결 중...");
        public string Error { get; private set; } = "";
        public readonly Dictionary<ulong, PawnState> Roster = new Dictionary<ulong, PawnState>();
        public event Action SessionChanged;

        // ---- Host election and migration (Docs/Network/HOST.md) ----
        // The host role is numbered: every change of host raises the epoch, and
        // the highest epoch a player can see wins. Only the lobby owner can write
        // the room's "host"/"epoch", so a successor that does not own the lobby
        // yet announces itself with its own member data "claim" first.
        public int Epoch => epoch;
        // This machine's HostFitness.Base (benchmark and hardware), set by whoever
        // runs the session once HostFitnessProbe has finished.
        public int LocalFitness { get; set; }
        // The same with this PC's live frame rate, which is what the election uses.
        public int CurrentFitness => HostFitness.WithFrames(RoomFitness, FrameMs);
        // R1149: the machine as this room takes it: half of it once it has given the match up because its game all but stood
        // (CheckStruggle), until the room's next match (EnterRound). Published as "base" like the score itself, so every PC
        // compares the same number.
        int RoomFitness => stalledIn != 0 && stalledIn == Match ? HostFitness.AfterStall(LocalFitness) : LocalFitness;
        ulong stalledIn;
        // This PC's smoothed frame time (ReportFrame), -1 until measured.
        public double FrameMs => frames.AverageMs;
        // Raised while in a match when the host changes: (previous, next).
        public event Action<ulong, ulong> HostChanged;
        // A few seconds of news in the status line: a new host, a filled seat.
        public string Note
        {
            get => !TellsHost && noteText == hostNote ? "" : noteText;
            private set => noteText = value;
        }
        string noteText = "";
        // How long a host may be silent before its successor steps in, and how
        // long after any start or handover that rule stays off: a scene load
        // freezes every PC for a few seconds and must not look like a dead host.
        public const float MigrateAfterSilence = 4f, MigrationGrace = 10f;
        // R503 [5]: after this long without the host, a seated player says so (member data "quiet"), well before the
        // successor's own MigrateAfterSilence, so the word has time to reach it.
        public const float QuietAfter = MigrateAfterSilence / 2f;
        // A host gone from the room whose successor never claims: give up.
        // R1052: no longer so - a seated player is always in the line of succession, and its turn comes (FollowHost).
        public const float OrphanTimeout = 10f;
        // R504: how long the next host in line has to step in before the one after it passes it over (it is frozen,
        // still loading, or behind the same broken router as the host). Well inside OrphanTimeout and the scene
        // links' 12 s silence, with time for the claim to reach the room.
        public const float PassOverAfter = 3f;
        // R503 [9]: how long Steam's connection may be down before this PC leaves its match or search.
        public const float LogoffGrace = 10f;
        // R503 [8]: how long a party member in a waiting room that closed waits for its leader's next room.
        public const float ClosedRoomWait = 8f;
        // R159: how long the start waits for a newcomer's machine score before electing without it.
        public const float StartFitnessWait = 5f;
        // R159: between two moves of the waiting room's host (the record and the room's ownership settle).
        public const float WaitingHandoffCooldown = 3f;
        // R294: how long a waiting-room handover may wait for Steam to move the room's ownership before
        // the room counts as lost (a host that has gone gets 2 seconds, as before).
        // R644: how long the PC a waiting room was handed to has to answer (its "wclaim") before the old host,
        // still the room's owner, takes the role back.
        public const float WaitingHandoffGrace = 10f;
        // R644 (user 11-14: the waiting room's host "강제 종료 됐을 때 혹은 나갔을 때 … pc 성능이 가장 좋은 사람에게 바로!
        // 전이", agreed at 3 seconds): how long a waiting room's host may be silent on the lobby's stream, once this PC
        // has heard it, before the next PC in line takes the role, and when a seated player says so ("wquiet").
        public const float WaitingSilence = 3f, WaitingQuietAfter = WaitingSilence / 2f;
        // R644: how long a seated player this host has been hearing may be silent before its seat in the waiting
        // room is given up (a PC that lost power stays in Steam's room for a long while).
        public const float PeerLostAfter = 3f;
        // R689: how long a waiting room just taken over keeps the seats its last host had given while this PC's Steam
        // does not list their players (the same 3 seconds a seated player this host stopped hearing keeps its seat).
        public const float AdoptedSeatHold = PeerLostAfter;
        // R644: how long a room's owner that does not host may keep the room from a host that took the role by a
        // claim before it counts as gone itself (GhostOwner) - a live owner passes the room on within a poll.
        public const float GhostAfter = 1.5f;
        // R644: in a running match, how long the room's owner waits for the new host's answer before it moves the
        // room to it anyway (the room's data has long reached Steam by then).
        public const float OwnerFallback = 3f;
        // R1197 (gap Y): longer. The room was moved to a new host that had not read the start yet (its record can take more than
        // 3 s to reach Steam): it stood as the owner of a room that still waited, and wrote over it. It answers first now.
        public const float StartFallback = 13f;
        // R644: how long a player without a seat stays in a waiting room whose host is gone and nobody took over.
        public const float UnseatedOrphan = 4f;
        // Between a start or handover and the next handover for slowness.
        public const float StruggleCooldown = 45f;
        // R536: a change in who is in a running match (a player into an empty seat, a player gone, a machine score
        // that has just reached the room) is weighed once it has stood LiveElectSettle - a newcomer's match scene
        // has then been up that long, so it holds the poses a new host carries on from - and not within
        // LiveElectCooldown of the start or of a handover.
        public const float LiveElectSettle = 5f, LiveElectCooldown = 10f;
        // ---- Loading and a shared start (MatchStart) ----
        // How far this PC's match scene has loaded; published as member data "load".
        public void ReportLoading(int percent)
        {
            loadPercent = MatchStart.Clamp(percent);
            if (loadPercent < MatchStart.Ready) readySince = -1;
            else if (readySince < 0) readySince = Time.realtimeSinceStartup;
        }
        // R502: the clock the start time is written on, the runtime's shared clock
        // (Steam's whole seconds plus the local fraction). Steam's whole seconds without one.
        public Func<double> SharedClock { get; set; }
        double SharedNow() => SharedClock != null ? SharedClock() : ServerNow();
        // How far a player's match scene has loaded, 0-100. Bots have nothing to load.
        public int LoadPercent(ulong id) =>
            BotIdentity.IsBot(id) ? MatchStart.Ready : id == Self ? loadPercent : MatchStart.Parse(MemberData(Match, id, "load"));
        // The shared-clock time the host picked for everyone to start; 0 until then.
        // R1183: a time further away than any start is none (MatchStart.Sane): "go" is the room owner's to write, and with one a
        // million years off nobody's match began and nobody's screen gave up waiting.
        public double StartAt => MatchStart.Sane(MatchStart.ParseTime(Data(Match, "go")), SharedNow());
        // R548: the shared-clock time the host started the match (StartNow), 0 until then: every PC's entrance screen plays
        // Pawn Rush's course reveal from it, so all show the same beat at the same moment.
        public double BegunAt => MatchStart.Sane(MatchStart.ParseTime(Data(Match, "begun")), SharedNow());   // R1183, as StartAt
        // ---- Sword Fight's pick on the entrance screen (R624, SwordPickDraft) ----
        // A started Sword Fight match: its entrance screen shows "매칭 완료!" and the piece cards from BegunAt.
        // JY-sword-rework: in any version (without the picks the scene's host would deal random pieces).
        public bool SwordPicking => Match != 0 && Started && MatchMode != null && GameModes.Sword(MatchMode.Key);
        // This player's pick, as member data "pick" ("<piece>,<shared time>"): each player writes only its own, so it
        // survives a change of host. Picking again (after a teammate took the piece first) writes over it.
        public void PickSword(PieceKind piece)
        {
            if (!SwordPicking || !SwordPickDraft.Pickable(piece)) return;
            string text = SwordPickDraft.Encode(piece, SharedNow());
            ownPick = text; ownPickMatch = Match;
            SteamMatchmaking.SetLobbyMemberData(Id(Match), "pick", text);
        }
        string ownPick = "";
        ulong ownPickMatch;
        // Everyone in the match with the pick each has written (bots none: they are drawn at the close), by id.
        public List<SwordPickDraft.Entry> SwordPickEntries()
        {
            var list = new List<SwordPickDraft.Entry>();
            foreach (var p in Roster.Values.OrderBy(p => p.Id))
            {
                var e = new SwordPickDraft.Entry { Id = p.Id, Team = p.Team, Bot = BotIdentity.IsBot(p.Id) };
                if (!e.Bot)
                {
                    string text = MemberData(Match, p.Id, "pick");
                    // Our own write reads back at once here, whatever Steam's cache does meanwhile.
                    if (p.Id == Self && ownPickMatch == Match && ownPick != "") text = ownPick;
                    PieceKind piece; double at;
                    if (SwordPickDraft.Decode(text, out piece, out at)) { e.Piece = piece; e.At = at; }
                }
                list.Add(e);
            }
            return list;
        }
        // Everyone's piece once the picks have closed: what the scene's host starts the match with (SwordFightMatch).
        public Dictionary<ulong, PieceKind> SwordPicksFinal() =>
            SwordPickDraft.Final(SwordPickEntries(), BegunAt, SwordPickDraft.Seed(Match));
        // R543: the size the teams started the match with, the larger of the two (the room's "seats", written at the
        // start before "playing": every PC in the match reads the same number, and a player who comes back reads it
        // again). The Pawn Rush mini-games are scaled to it (MiniGameScale). While the room does not say - a start
        // from an older build - the players seated now.
        public string StartSeats => Data(Match, "seats");
        public int StartTeamSize
        {
            get
            {
                var seats = Starters.DecodeCapacity(Data(Match, "seats"));
                if (seats != null && Math.Max(seats[0], seats[1]) > 0) return Math.Max(seats[0], seats[1]);
                return Math.Max(1, Math.Max(Roster.Values.Count(p => p.Team == 0), Roster.Values.Count(p => p.Team == 1)));
            }
        }
        // R745 (user 11-21: "각 팀 2명 이상"): whether the started match counts for the 순위 boards - a room matchmaking
        // made, every seat a person's, RankRules.MinSide a side or more (RankRules.RankedMatch). Read from what the
        // room wrote at its start ("private", "seats", "starters"), so every PC in the match, a new host and a player
        // who comes back read the same answer, whoever leaves later. A room whose "private" is not "0" never counts.
        public bool RankedMatch
        {
            get
            {
                if (Match == 0 || !Started) return false;
                if (rankedFor == Match) return rankedIs;
                // R1183: nor with a bot in it, whatever the room's line-up calls it (the room's owner writes that).
                if (Roster.Keys.Any(BotIdentity.IsBot)) return false;
                string starters = Data(Match, "starters");
                bool ranked = RankRules.RankedMatch(Data(Match, "private") == "0", Data(Match, "seats"), starters);
                // Kept for the match once the room says who started it (that never changes; the links ask every frame).
                if (starters != "") { rankedFor = Match; rankedIs = ranked; }
                return ranked;
            }
        }
        ulong rankedFor;
        bool rankedIs;
        // Only a host that owns the room can write it (HOST.md), so a successor
        // still waiting for ownership leaves the start to the next poll.
        public bool CanAnnounceStart => IsHost && Started && Owner(Match) == Self;
        public void AnnounceStart(double at)
        {
            if (CanAnnounceStart && StartAt == 0) Set(Match, "go", MatchStart.FormatTime(at));
        }
        // R502: the host picks the start here, on every poll, not on its loading screen. A
        // successor that took over after its own screen had stopped waiting
        // (MatchStart.ClientGiveUp) never picked one, and the match never started. Once this
        // PC has loaded: when every player has, or MaxWait after its own load or its takeover.
        void AnnounceStartWhenDue(float now)
        {
            if (StartAt != 0 || !CanAnnounceStart || readySince < 0) return;
            if (MatchStart.ShouldStart(Roster.Keys.Select(LoadPercent), now - Math.Max(readySince, hostSince)))
                AnnounceStart(SharedNow() + MatchStart.LeadFor(MatchMode?.Key));
        }
        int loadPercent, publishedLoad = -1;
        // R502: since when this PC has had its match scene ready (realtime), -1 while loading.
        float readySince = -1;
        // ---- Coming back into a started match (R538, Starters) ----
        // The started match this player was seated in last, 0 for none: the one it may come back to. Kept between
        // runs by the game (LoadRejoin / SaveRejoin), so a crash or a closed game can come back as well.
        ulong rejoinMatch;
        bool rejoinLoaded;
        // This player is on its way back into that match, or back in it (until it leaves again): its own business,
        // not its party's - the party's route is neither followed nor written meanwhile.
        bool rejoining;
        // What the lobby knows of that match so far: asked from Steam every RejoinPoll, and whether Steam has said the
        // room is gone.
        float nextRejoinPoll;
        int rejoinUnanswered;   // R1183: times this player went back into that match and nobody answered
        bool rejoinGone;
        // R525: waiting-room players without a seat yet, by when the host first saw them (SeatingJoiners).
        readonly Dictionary<ulong, float> unseatedSince = new Dictionary<ulong, float>();
        // What this host last set the room's Steam joinable flag to: -1 unknown, 0 or 1.
        int joinable = -1;
        // ---- Chat (Docs/Architecture/UI.md "채팅", R61) ----
        // Lines arrive through Steam lobby chat, which echoes our own lines back to
        // us too: the log shows what Steam actually delivered.
        public readonly ChatLog Chat = new ChatLog();

        // R529 (user 11-09: "파티초대 메시지가 인게임에서 출력될 수 있게"): party invites this PC received (Steam's
        // LobbyInvite_t, sent by InviteToParty), oldest first, each for InviteLasts seconds. The lobby shows the newest
        // with 수락 / 거절 and a match scene's chat gets a party line; Steam's own overlay notice still comes as well.
        // An invite used to reach the game only once accepted in the overlay (GameLobbyJoinRequested_t).
        public struct PartyInvite { public ulong From, Lobby; public float At; }
        public const float InviteLasts = 300f;
        public const int InvitesKept = 3;
        readonly List<PartyInvite> invites = new List<PartyInvite>();
        public IReadOnlyList<PartyInvite> Invites => invites;
        // R674: whose invites this PC takes (the settings window's 파티 초대 받기, set by the runtime); null takes all.
        // Only what this PC shows: Steam's own overlay notice still comes, and nothing is sent back.
        public Func<ulong, bool> TakesInviteFrom;

        // A Steam friend of this player's (the immediate friends list, as the friends panel shows it).
        public bool IsFriend(ulong id)
        {
            foreach (var friend in Friends()) if (friend.Id == id) return true;
            return false;
        }
        public bool CanChat(ChatChannel channel) =>
            Online && (channel == ChatChannel.Party ? Party != 0 :
                       channel == ChatChannel.All ? Match != 0 : Match != 0 && Roster.ContainsKey(Self));
        // Sends one line. "" once it is on its way (or there was nothing to send),
        // otherwise why not, for the chat box to show.
        public string Say(ChatChannel channel, string text)
        {
            text = ChatText.Clean(text);
            if (text == "") return "";
            if (!CanChat(channel)) return Loc.F("지금은 {0} 채팅을 쓸 수 없어요.", Loc.T(ChatText.Label(channel)));
            if (!chatThrottle.TryPass(Time.realtimeSinceStartup)) return Loc.T("1초에 한 번까지 보낼 수 있어요.");
            int team = channel == ChatChannel.Team ? Roster[Self].Team : 0;
            byte[] bytes = Encoding.UTF8.GetBytes(ChatText.Encode(channel, team, text));
            ulong lobby = channel == ChatChannel.Party ? Party : Match;
            return SteamMatchmaking.SendLobbyChatMsg(Id(lobby), bytes, bytes.Length) ? "" : Loc.T("메시지를 보내지 못했어요.");
        }
        readonly ChatThrottle chatThrottle = new ChatThrottle();
        // The party and match the log's channels belong to, and who was in them,
        // for the "들어왔어요 / 나갔어요" notices.
        ulong chatParty, chatMatch;
        bool chatMatchLive;
        readonly HashSet<ulong> chatPartyMembers = new HashSet<ulong>(), chatMatchPlayers = new HashSet<ulong>();
        // R1166: everyone in the match room at the last look (FollowChat), and the name each person of the party and the match
        // chose: Steam forgets both the moment they leave, and their last line and the note of their leaving come after.
        readonly HashSet<ulong> chatMatchMembers = new HashSet<ulong>();
        readonly Dictionary<ulong, string> chatNicks = new Dictionary<ulong, string>();
        // R1183: what is left of each player's lines (Hear).
        readonly Dictionary<ulong, AskBudget> chatAsks = new Dictionary<ulong, AskBudget>(), requestAsks = new Dictionary<ulong, AskBudget>();

        readonly FrameMonitor frames = new FrameMonitor();
        int epoch, publishedFit, publishedBase;
        // R295: the claim this PC made (Promote), read from here rather than from
        // the member data, which Steam may not have echoed back yet.
        int ownClaim;
        // R503 [5]: what this PC last wrote as its member data "quiet".
        string publishedQuiet = "";
        // R503 [9]: since when Steam's connection has been down (-1 while up), and whether that has left the match.
        float loggedOffSince = -1;
        bool logoffLeft;
        // R503 [7]: the party came into this room by its number (JoinPrivateMatch) and asked for this room only.
        bool joinedByNumber;
        // R504: the next host in line this PC passed over (member data "past"), and since when it has been waiting for
        // that one to step in (-1 while there is nothing to wait for).
        // R1052: everyone before it in line it passed over (ids, comma-separated, as "wpast"), and the place in line it
        // has waited at since then.
        string ownPast = "";
        float passOverSince = -1;
        int passOverPlace;
        // R1052: on a running match's host, how long each seated player it has heard has been silent, as its scene link
        // says (ReportPeerSilence; SteamPawnRushLink, LabNetLink). Kept apart from the waiting room's peerSilence: nobody
        // loses a seat by it (a player whose scene still loads, or that froze a moment, plays on), it only keeps the match
        // from being handed to one silent for PeerLostAfter (LivePeerLost).
        readonly Dictionary<ulong, float> livePeerSilence = new Dictionary<ulong, float>();
        // R504: the match is over and this host has yet to write it into the room (it does not own it yet).
        bool endWanted;
        string publishedLoc = "", localLoc = "";
        // R159: a start that waits for a newcomer's machine score (StartGame); a
        // waiting-room host that took the room over and reads its reservations once
        // it owns it; the next waiting-room election.
        // R1197: and whether the room was full for its size at the last poll (MatchFixes.MendHoles).
        bool startWanted, adoptReservations, startFull;
        // R295: the player this waiting-room host handed the room to, while the
        // room is still ours (Steam has not moved it yet).
        ulong waitingHandedTo;
        // R644: when that was; the waiting room's own host number and this PC's claim to it ("wepoch", "wclaim":
        // apart from a running match's "epoch" / "claim", which start at 1 with the match); what this PC last wrote
        // as "wquiet"; the reservations as last written to the room ("resv"), without their deadlines.
        float handedAt;
        int wepoch, ownWClaim;
        string publishedWQuiet = "", publishedResv = "";
        // R644: the hosts in line this PC passed over in the waiting room (member data "wpast": ids, comma-separated).
        string ownWPast = "";
        // R644: since when the waiting room has not been its host's own (-1: it is), for RoomHeld.
        float ownerAwaySince = -1;
        // R644: rooms this party's search does not try again for a while (a room that ended, or never gave a seat).
        readonly Dictionary<ulong, float> avoidRooms = new Dictionary<ulong, float>();
        public const float AvoidRoomFor = 90f;
        // R644: an owner of the waiting room that neither hosts it nor passes it on (a PC that lost power: Steam
        // keeps it in the room, and only the owner can write the room). 0 for none; since when the owner has looked so.
        ulong ghost;
        float strandedSince = -1;
        // R644: seated players as this waiting-room host hears them on the lobby's stream (seconds of silence, from
        // SteamMotion), and those silent for PeerLostAfter: no longer counted as in the room.
        readonly Dictionary<ulong, float> peerSilence = new Dictionary<ulong, float>();
        readonly HashSet<ulong> lostPeers = new HashSet<ulong>();
        // R689 (the 11-15 build test, the third waiting room): a PC that a waiting room has just come to reads its seats
        // once the room is its own, and used to give up at once the seat of anyone its Steam did not list right then.
        // On 11-15 the PC the room came to did not list the room's maker for that moment (the maker's name came out as
        // its Steam name, the room one short): the maker's seat went, and the maker, finding itself off the roster, left
        // ("예약이 해제되었거나 파티원 연결이 끊겼습니다"). Those the last host had seated (adoptedSeats) now count as in
        // the room until adoptedUntil, AdoptedSeatHold after the room became this PC's.
        readonly HashSet<ulong> adoptedSeats = new HashSet<ulong>();
        float adoptedUntil = -1;
        // R1037: when this PC's Steam last listed each member of the waiting room it is in (HoldAdoptedSeats).
        readonly Dictionary<ulong, float> lastListed = new Dictionary<ulong, float>();
        ulong listedRoom; float listedAt;
        // R1138 (gap P): who this PC saw come into that room while its roster had them already (a player that had left that seat
        // is back), when, and the answer the room had for them then: another one since means its host has heard them. See
        // HoldingUnlistedSeat.
        readonly Dictionary<ulong, KeyValuePair<float, string>> cameBack = new Dictionary<ulong, KeyValuePair<float, string>>();
        // R644: the waiting room this party member left on its own (0: none): it follows its party again once the
        // party moves on from that room.
        ulong leftRoom;
        // R1157: the started match this member left while its party's route still named it. The party's next move away from that
        // match takes the member along again, as leftRoom does for a waiting room. "idle" did that alone: a leader that starts
        // the next search as it comes out of the match (다시 매칭) may go from the one to the other with nothing between, and the
        // members who had left before it stood in the lobby through the whole search.
        ulong leftMatch;
        // R644: the PC that did not answer this host's last handover (its game hung), and when: it is not handed
        // the room again for UnansweredFor, or the room would go to it and come back every few seconds.
        ulong unanswered;
        float unansweredAt;
        public const float UnansweredFor = 30f;
        float startWaitSince = -1, nextWaitElect;
        // R294: what the waiting-room election last wrote to the log.
        string lastWaitElection = "";
        float hostSilence, hostSince = -1, orphanSince = -1, nextFitPublish, nextSuccessors, nextOwnerFix, lastHandoff = -1000, noteUntil;
        // R536: the players this host weighed last in the running match (null: none yet - it takes the room as it
        // finds it), the players as they stand now, and since when they have stood so (ElectLive).
        string liveElectorate, liveSeen = "";
        float liveSeenSince;
        readonly TeamReservations reservations = new TeamReservations();
        readonly List<IDisposable> callbacks = new List<IDisposable>();
        readonly List<IDisposable> calls = new List<IDisposable>();
        readonly Queue<ulong> candidates = new Queue<ulong>();
        readonly Dictionary<ulong, string> cancelBaseline = new Dictionary<ulong, string>();
        readonly byte[] chatBuffer = new byte[2048];
        ulong[] queuedMembers = Array.Empty<ulong>();   // humans + declared party bots
        ulong[] queuedHumans = Array.Empty<ulong>();    // humans only, for roster-change detection
        ulong partyOwner, playingParty;
        string publishedPlaying = "";
        string ticket = "", presence, carriedError, queuedMode = GameModes.Default.Key;
        int queuedSize = MatchFormat.Default;
        bool pending, admitted, seenRoster, privateRoom, cancelledFollower, disposed;
        int generation;
        float nextPoll, nextSearch, deadline, nextRequest, mergeAt, invalidHostSince = -1;
        int emptySearches;
        // R1138: a searching party's leader in a room whose host has not answered its request yet, and until when it waits for
        // that answer although the room's roster has it on already (PollMatch).
        bool AwaitsAnswer => IsLeader && Searching && !rejoining && !admitted;
        public const float AnswerWait = 10f;
        float answerBy; ulong answerOwner;

        // "reserve": a party's seats (ticket, party, members). "manage" (R533): the manager's ask of the host (op, and
        // for some a target player or a team; seq numbers the ask, so one sent a few times over is done once).
        [Serializable] sealed class Request { public string kind, ticket; public ulong party; public ulong[] members; public string op; public ulong target; public int team, seq; }
        // R533: the manager seen last (for the notice when it changes); this manager's asks on their way to the host
        // (each repeated for a while); and, on the host, the asks it has done, by who asked.
        ulong lastManager;
        sealed class PendingAsk { public string Op; public ulong Target; public int Team, Seq; public float Until, Next; }
        readonly List<PendingAsk> asks = new List<PendingAsk>();
        int askSeq;
        readonly Dictionary<ulong, HashSet<int>> asksDone = new Dictionary<ulong, HashSet<int>>();
        // Players a manager put out of a room, as the room keeps them ("kicked"): this many at most, the oldest dropped.
        const int KickedKept = 24;
        [Serializable] sealed class RosterData { public Member[] members; }
        [Serializable] sealed class Member { public ulong id; public int team, slot; }

        public SteamSession(string build = "", bool allowPublicBots = true)
        { Build = build ?? ""; AllowPublicBots = allowPublicBots; }

        static CSteamID Id(ulong id) => new CSteamID(id);
        // R792: the name this PC shows - another player as "플레이어 N" while streamer mode hides names (StreamerMode);
        // RealName is the one the player chose.
        public string Name(ulong id)
        {
            string real = RealName(id);
            return BotIdentity.IsBot(id) || !Online ? real : StreamerMode.Name(id, real, id == Self);
        }

        // R1226 (37): the player in a line of Player.log.
        public string LogName(ulong id) => PlayerLog.Who(id, Name(id));

        public string RealName(ulong id)
        {
            if (BotIdentity.IsBot(id)) return Roster.TryGetValue(id, out var bot) ? "BOT " + (bot.Slot + 1) : "BOT";
            if (!Online) return id.ToString();
            if (id == Self && localName != "") return localName;
            // The name each player chose (R84), published with the party and the match
            // room; anyone who has none, or an older build, keeps their Steam name.
            string nick = Nick(Match, id);
            if (nick == "") nick = Nick(Party, id);
            // R918: a player met in the practice yard is in neither (another match room, another mode): its yard room has it.
            if (nick == "") nick = Nick(Yard, id);
            return nick != "" ? nick : SteamName(id);
        }
        // R1183: a Steam name safe to show (PlayerNames.FromSteam).
        const string Nameless = "Steam 사용자";
        static string SteamName(ulong id, bool friend = false)
        {
            string name = PlayerNames.FromSteam(SteamFriends.GetFriendPersonaName(Id(id)), friend);
            return name != "" ? name : Nameless;
        }
        // R1183: what other rooms are told of this player's party: the same word for every member, and not the party lobby's own
        // number. That stood in the public room's seat book and in the practice yard's member data, readable from the outside,
        // and whoever has a lobby's number can walk into it: a stranger in the party, with its chat and its voices.
        ulong PartyMark
        {
            get
            {
                if (Party == 0) return 0;
                // The first word read stays for as long as the party does: a request asked again under another mark is another
                // party's to the host. One without a word (not here yet) is marked by a word of this PC's own meanwhile.
                if (markedParty == Party && markedKey != "") return partyMark;
                string key = Data(Party, "mark");
                if (markedParty == Party && key == "") return partyMark;
                markedParty = Party; markedKey = key;
                partyMark = TeamReservations.Mark(Party, key != "" ? key : ownMark);
                return partyMark;
            }
        }
        ulong markedParty, partyMark;
        string markedKey = "";
        readonly string ownMark = Guid.NewGuid().ToString("N");
        // R645 (11-14, 사용자 "실제 스팀 아이콘으로"): a player's Steam profile picture (184 px), null for a bot, offline,
        // or while Steam is still fetching it (Steam answers -1 until then; asking for the user's info starts the fetch
        // for a player who is not a friend). Each picture is read once and kept.
        readonly Dictionary<ulong, Texture2D> avatars = new Dictionary<ulong, Texture2D>();
        readonly HashSet<ulong> avatarAsked = new HashSet<ulong>();
        public Texture2D Avatar(ulong id)
        {
            if (!Online || id == 0 || BotIdentity.IsBot(id)) return null;
            if (StreamerMode.HideNames && id != Self) return null;   // R792: streamer mode, no faces of others
            if (avatars.TryGetValue(id, out var kept)) return kept;
            int image = SteamFriends.GetLargeFriendAvatar(Id(id));
            if (image <= 0)
            {
                // 0: no picture yet known - ask Steam for the player once; -1: on its way
                if (image == 0 && avatarAsked.Add(id)) SteamFriends.RequestUserInformation(Id(id), false);
                return null;
            }
            if (!SteamUtils.GetImageSize(image, out uint w, out uint h) || w == 0 || h == 0) return null;
            var rgba = new byte[w * h * 4];
            if (!SteamUtils.GetImageRGBA(image, rgba, rgba.Length)) return null;
            // Steam's rows run top down, a texture's bottom up
            var flipped = new byte[rgba.Length];
            int row = (int)w * 4;
            for (int y = 0; y < h; y++) Buffer.BlockCopy(rgba, y * row, flipped, ((int)h - 1 - y) * row, row);
            var texture = new Texture2D((int)w, (int)h, TextureFormat.RGBA32, false) { name = "SteamAvatar " + id, wrapMode = TextureWrapMode.Clamp };
            texture.LoadRawTextureData(flipped);
            texture.Apply(false, true);
            avatars[id] = texture;
            return texture;
        }

        static string Nick(ulong lobby, ulong id)
        {
            string nick = MemberData(lobby, id, "nick");
            return PlayerNames.Showable(nick) ? nick : "";
        }

        // The name chosen on the name screen (R84), set by the game: shown for this
        // player here and published as member data "nick" of the party and the match
        // room for everyone else. Empty (or not a valid name) means the Steam name.
        public string LocalName
        {
            get => localName;
            set => localName = PlayerNames.Showable(value) ? value : "";
        }
        string localName = "", nickPartyValue = "", nickMatchValue = "";
        ulong nickParty, nickMatch;

        // Written when the room or the name changed; Steam clears member data when a
        // player leaves, so a new room always gets it again.
        void PublishNick()
        {
            if (Party == 0) nickParty = 0;
            else if (Party != nickParty || nickPartyValue != localName)
            {
                SteamMatchmaking.SetLobbyMemberData(Id(Party), "nick", localName);
                nickParty = Party; nickPartyValue = localName;
            }
            if (Match == 0) nickMatch = 0;
            else if (Match != nickMatch || nickMatchValue != localName)
            {
                SteamMatchmaking.SetLobbyMemberData(Id(Match), "nick", localName);
                nickMatch = Match; nickMatchValue = localName;
            }
        }
        // Voice chat (R131, SteamVoice): whether this player has it on, published as member data "vc" of
        // the party and the match room, so the others' match sheets can say "음성 꺼짐". Nothing
        // published (an older build) reads as on.
        public bool VoiceOn { get => voiceOn; set => voiceOn = value; }
        public bool VoiceOff(ulong id)
        {
            if (id == 0 || BotIdentity.IsBot(id)) return false;
            if (id == Self) return !voiceOn;
            string value = MemberData(Match, id, "vc");
            if (value == "") value = MemberData(Party, id, "vc");
            return value == "0";
        }
        bool voiceOn = true;
        string voicePartyValue = "", voiceMatchValue = "";
        ulong voiceParty, voiceMatch;

        void PublishVoice()
        {
            string value = voiceOn ? "1" : "0";
            if (Party == 0) voiceParty = 0;
            else if (Party != voiceParty || voicePartyValue != value)
            {
                SteamMatchmaking.SetLobbyMemberData(Id(Party), "vc", value);
                voiceParty = Party; voicePartyValue = value;
            }
            if (Match == 0) voiceMatch = 0;
            else if (Match != voiceMatch || voiceMatchValue != value)
            {
                SteamMatchmaking.SetLobbyMemberData(Id(Match), "vc", value);
                voiceMatch = Match; voiceMatchValue = value;
            }
        }
        public ulong[] PartyMembers => Party == 0 ? Array.Empty<ulong>() : Members(Party).OrderBy(x => x).ToArray();
        // R1168: the same without new memory, for one who asks every frame (SteamVoice).
        public void PartyInto(HashSet<ulong> into)
        {
            into.Clear();
            AddMembers(Party, into);
        }
        static void AddMembers(ulong room, HashSet<ulong> into)
        {
            if (room == 0) return;
            var lobby = Id(room);
            for (int i = 0, n = SteamMatchmaking.GetNumLobbyMembers(lobby); i < n && i < MaxRoomMembers; i++)
                into.Add(SteamMatchmaking.GetLobbyMemberByIndex(lobby, i).m_SteamID);
        }
        // R1183 (user 12-25: "중계로 바꿔줘"): whether Steam may connect this PC straight with that player, as it could with everybody
        // before (each player's own Steam setting decides): somebody of this player's party, or in a room of the party's own
        // (InOwnRoom). Everybody else - a random match's other players, the practice yard's - is met on Valve's relays only,
        // so that neither side is shown the other's IP address (SteamPeer). Whoever is not known here is a stranger.
        public bool MayGoStraight(ulong id) => knownNow.Contains(id) || (InOwnRoom && (id == Host || Roster.ContainsKey(id)));
        // Strangers may be about: the room of a random match, or the practice yard.
        public bool AmongStrangers => (Match != 0 && !InOwnRoom) || Yard != 0;
        // The room is one this party's leader made (방 생성) or came into by its number. The room's word for it ("private") is
        // not enough: its owner writes that, and one after the others' addresses could write it into the room of a random match.
        // The way this PC came in says it (CameIn), and nothing from before: a room the party made and has left can be opened
        // to random matching by whoever stayed in it. Not kept when the game closes: coming back after a crash (Rejoin) is
        // over relays, and the match is the same.
        // R1223: nor a room that stands on the public list, or has: strangers come into it (SteamSession.Rooms.cs).
        bool InOwnRoom => privateRoom && Match != 0 && Match == ownRoom && !OpenedToAll;
        ulong ownRoom;
        // Into `Match`: a leader made it or had its number (`own`), or found it by a search; a member goes by its leader's word
        // (CallParty); back in a match, it is as it was.
        void CameIn(bool own) => ownRoom = own && privateRoom ? Match : 0;
        // The leader calls its party into `Match` ("route"), and says whose room it is in the same write ("own"): Steam sends the
        // two together, so no member goes by an old word for it.
        void CallParty()
        {
            Set(Party, "own", ownRoom.ToString(CultureInfo.InvariantCulture));
            Set(Party, "route", Match.ToString());
        }
        // The party, and all in a room of its own (one who has just come in is on nobody's roster yet), as of this frame
        // (Tick) - and as of now for an answer to somebody new (SteamPeer.Accept).
        readonly HashSet<ulong> knownNow = new HashSet<ulong>();
        public void ReadKnown()
        {
            PartyInto(knownNow);
            if (InOwnRoom) AddMembers(Match, knownNow);
        }
        static ulong Owner(ulong lobby) => lobby == 0 ? 0 : SteamMatchmaking.GetLobbyOwner(Id(lobby)).m_SteamID;
        static string Data(ulong lobby, string key) => lobby == 0 ? "" : SteamMatchmaking.GetLobbyData(Id(lobby), key);
        static string Route(ulong lobby) { string r = Data(lobby, "route"); return string.IsNullOrEmpty(r) ? "idle" : r; }
        // R1011 (gap E of the 12-05 matchmaking load simulation): as many as the largest room the game makes holds - a
        // room a player made takes 12 + SpectatorSeats. Read up to 12 only, the 13th to 16th of such a room were nobody
        // to the host: their seat requests went unheard (OnChat) and their spectators' seats were taken back for being
        // away (KeepSpectators), so they waited 28 s and were turned out.
        // R1223: a public room lets a few more in than it has seats (PublicRooms.MemberLimit).
        const int MaxRoomMembers = PublicRooms.MemberLimit;
        static HashSet<ulong> Members(ulong lobby)
        {
            var ids = new HashSet<ulong>();
            for (int i = 0, n = SteamMatchmaking.GetNumLobbyMembers(Id(lobby)); i < n && i < MaxRoomMembers; i++)
                ids.Add(SteamMatchmaking.GetLobbyMemberByIndex(Id(lobby), i).m_SteamID);
            return ids;
        }
        // R644: who is in the match room as far as seats go: Steam's members without an owner that has gone silent
        // (ghost) and, on a waiting room's host, without the players it stopped hearing (lostPeers). Steam keeps a
        // PC that lost power in the room for a long while.
        HashSet<ulong> PresentNow()
        {
            var present = Members(Match);
            if (Started) return present;
            if (ghost != 0) present.Remove(ghost);
            if (IsHost)
            {
                present.ExceptWith(lostPeers);
                // R689: and, for a moment after the waiting room became this PC's, those its last host had seated.
                if (Time.realtimeSinceStartup < adoptedUntil)
                    foreach (ulong id in adoptedSeats) if (id != ghost && !lostPeers.Contains(id)) present.Add(id);
            }
            return present;
        }
        // R689: the seats the last host left in a waiting room this PC has just taken over, as its roster has them, stand
        // for AdoptedSeatHold for anyone this PC's Steam does not list yet (PresentNow).
        // R1037 (gap K, the 12-09 load simulation): not for one this PC's own Steam stopped listing longer ago than that
        // hold lasts (lastListed, kept while this PC is in the waiting room) - that player left. A room whose host changed
        // again and again (a better PC came in every few seconds) started the hold afresh each time, so a leaver stayed
        // on its roster for many seconds: a seat nobody could have, and a player on two rooms' rosters.
        // R1138 (gap P): unless its party's leader is in the room (LeaderHere).
        void HoldAdoptedSeats(float now)
        {
            adoptedSeats.Clear();
            var listed = Members(Match);
            foreach (ulong id in Roster.Keys)
                if (id != Self && !BotIdentity.IsBot(id) && (LeaderHere(id, listed) || !(lastListed.TryGetValue(id, out float seen) && now - seen > AdoptedSeatHold))) adoptedSeats.Add(id);
            adoptedUntil = now + AdoptedSeatHold;
            var unlisted = adoptedSeats.Where(id => !listed.Contains(id)).ToList();
            if (unlisted.Count > 0)
                Diagnose($"넘겨받은 대기실: Steam 목록에 지금 없는 {string.Join(", ", unlisted.Select(Who))} 님의 자리를 {AdoptedSeatHold:0}초 지킴");
        }
        // R1138 (gap P): this player is gone and its party's leader is in the room: they may have left it together, and the
        // leader came back while the room changed hosts and nobody could answer it. It asks for its party's seats every two
        // seconds (SeatParty); given up before the new host has heard it, they went to others, and the room filled up and
        // started with the leader alone.
        bool LeaderHere(ulong id, HashSet<ulong> listed)
        {
            var g = reservations.Find(id);
            return g != null && g.Leader != id && g.Leader != Self && listed.Contains(g.Leader);
        }
        // R1037 (gap K of the 12-09 matchmaking load simulation, SESSION §15): while those seats are held, one of them is
        // for somebody this PC's Steam does not list - still on its way into this PC's view (what R689 holds the seat
        // for), or gone: a player who called its matching off within the 3 s after the room changed hands was still
        // counted as in the room, the last seat filled, and the room started with the leaver among its starters - a side
        // one short (7 ~ 24 times a 6,000-player run). The room does not start meanwhile (HostCanStart): at most
        // AdoptedSeatHold later the player is listed, or its seat goes and the room is no longer full.
        // R1138 (gap P): or for a party's leader that left and came back while nobody could hear it (it asks for its party's
        // seats every two seconds, SeatParty): the room had started by the time it was heard, with the leader in its old
        // seat, alone. A public room gives whoever came back to such a seat (cameBack) as long, to ask.
        bool HoldingUnlistedSeat
        {
            get
            {
                if (Match == 0 || Started || adoptedSeats.Count == 0) return false;
                float now = Time.realtimeSinceStartup, adopted = adoptedUntil - AdoptedSeatHold;
                // R1138: Steam's list is read only while a seat can still hold the room: the screens ask this every frame.
                HashSet<ulong> listed = null;
                foreach (ulong id in adoptedSeats)
                {
                    bool asks = !privateRoom && cameBack.TryGetValue(id, out var back) && back.Key > adopted - AnswerWait &&
                                now < Math.Max(back.Key, adopted) + AdoptedSeatHold && Data(Match, "grant_" + id) == back.Value;
                    if (now >= adoptedUntil && !asks || id == ghost || lostPeers.Contains(id) || reservations.Find(id) == null) continue;
                    if (listed == null) listed = Members(Match);
                    if (listed.Contains(id) ? asks : now < adoptedUntil) return true;
                }
                return false;
            }
        }
        static void Set(ulong lobby, string key, string value) => SteamMatchmaking.SetLobbyData(Id(lobby), key, value);
        static bool Live(ulong lobby) => Data(lobby, "phase") == "playing";
        bool Compatible(ulong lobby, string kind) => Incompatibility(lobby, kind) == null;
        // Null when the lobby is ours to join, otherwise the reason for the player.
        string Incompatibility(ulong lobby, string kind)
        {
            if (Data(lobby, "kind") != kind) return Loc.T("방이 가득 찼거나 닫혔습니다.");
            if (Data(lobby, "protocol") != Protocol || Data(lobby, "build") != Build)
            {
                string theirs = Data(lobby, "build");
                return Loc.F("게임 버전이 다릅니다. (내 버전 {0}, 상대 {1}) 같은 빌드로 맞춘 뒤 다시 시도하세요.", Show(Build), Show(theirs));
            }
            // R1197: nor a room that plays what this build does not know (a test build's 폰 러쉬 추가판, GameModes.PlusOffered): it
            // would read as 폰 러쉬 here, and two PCs would play one match by different rules. The build tag keeps such builds apart
            // already; this holds whatever it says, and with the matching's fixes off too.
            if (kind == "match" && !KnownMode(lobby))
                return Loc.F("게임 버전이 다릅니다. (내 버전 {0}, 상대 {1}) 같은 빌드로 맞춘 뒤 다시 시도하세요.", Show(Build), Show(Data(lobby, "build")));
            return null;
        }
        // (Nor is a match of such a mode one to go back to, RejoinMatch: it would be refused, and block everything else.)
        static bool KnownMode(ulong lobby) { string mode = Data(lobby, "mode"); return mode == "" || GameModes.Find(mode) != null; }
        static string Show(string build) => string.IsNullOrEmpty(build) ? Loc.T("알 수 없음") : build;
        // "+connect_lobby <id>", the form Steam passes both on the command line
        // and through a Rich Presence join.
        public static ulong ParseConnect(string text)
        {
            var parts = (text ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i + 1 < parts.Length; i++)
                if (parts[i] == "+connect_lobby" && ulong.TryParse(parts[i + 1], out ulong lobby)) return lobby;
            return 0;
        }
        // R697: a spectator is sent the match and answers with what it has heard.
        public bool IsPeer(ulong id) => Match != 0 && (id == Host || Roster.ContainsKey(id) || IsSpectator(id));
        static string MemberData(ulong lobby, ulong user, string key) => lobby == 0 ? "" : SteamMatchmaking.GetLobbyMemberData(Id(lobby), Id(user), key);
        static int ParseInt(string text) => int.TryParse(text, out int value) ? value : 0;
        // R1183: a machine score another PC wrote, no more than one can be (HostFitness.Base).
        static int ParseScore(string text) => Math.Max(0, Math.Min(ParseInt(text), HostFitness.MaxScore));
        static ulong ParseId(string text) => ulong.TryParse(text, out ulong value) ? value : 0;
        // Steam's server clock in whole seconds: the same on every PC, so a time a
        // host writes into the room still means the same to the next host.
        static double ServerNow() => SteamUtils.GetServerRealTime();

        // Every frame, from whoever runs the session: the frame time feeds the
        // host's slowness check and, through LocalFitness, the election.
        public void ReportFrame(float frameMs) => frames.Add(frameMs, Time.realtimeSinceStartup);
        // Every frame on a client, from the movement layer: seconds since the
        // host's last snapshot. A host silent this long is replaced.
        // R1048: not while this PC waits on its room's screen or its result for the room to open again: nobody is sending
        // it a stream then, and its silence is nothing to replace a host for.
        public void ReportHostSilence(float seconds) => hostSilence = HeldOut || AwayInResult ? 0 : seconds;
        // R644: every frame on a waiting room's host, from the lobby's stream: seconds since a seated player's last
        // input, for players it has heard at least once. One silent for PeerLostAfter gives up its seat.
        // R1052: and on a running match's host, from its scene link (SteamPawnRushLink, LabNetLink): kept apart
        // (livePeerSilence), and only the host's role is kept from a player silent that long (LivePeerLost).
        public void ReportPeerSilence(ulong id, float seconds)
        {
            if (!IsHost || id == Self || BotIdentity.IsBot(id)) return;
            if (Started) livePeerSilence[id] = seconds;
            else peerSilence[id] = seconds;
        }
        // R1052 (the 12-09 test with 11 PCs: a player left, and 8 s later its host left and handed the match to that
        // player - still in this host's Steam list - and three PCs took it over at once): a player this host's scene link
        // has not heard for PeerLostAfter is not handed the match, nor named in the order of succession. Not taken out of
        // the room or its roster (PresentNow): a client still loading the match scene must not be thrown out.
        bool LivePeerLost(ulong id) => IsHost && Started && livePeerSilence.TryGetValue(id, out float seconds) && seconds >= PeerLostAfter;
        // Those of the room's candidates the match may be handed to (this PC itself always).
        List<HostElection.Candidate> Heard(List<HostElection.Candidate> candidates) => candidates.Where(c => c.Id == Self || !LivePeerLost(c.Id)).ToList();

        // Steam's estimate of where this PC sits in the relay network, as text.
        // Empty until Steam has measured it (a few seconds after start).
        string LocalPingLocation()
        {
            if (localLoc != "") return localLoc;
            if (SteamNetworkingUtils.GetLocalPingLocation(out SteamNetworkPingLocation_t location) < 0) return "";
            SteamNetworkingUtils.ConvertPingLocationToString(ref location, out string text, Constants.k_cchMaxSteamNetworkingPingLocationString);
            return localLoc = text ?? "";
        }
        // Estimated round trip between two published locations, -1 when unknown.
        static int PingBetween(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return -1;
            if (!SteamNetworkingUtils.ParsePingLocationString(a, out SteamNetworkPingLocation_t first) ||
                !SteamNetworkingUtils.ParsePingLocationString(b, out SteamNetworkPingLocation_t second)) return -1;
            int ping = SteamNetworkingUtils.EstimatePingTimeBetweenTwoLocations(ref first, ref second);
            return ping >= 0 ? ping : -1;
        }

        /// <summary>R1225: Steam's guess of the round trip to somebody in the match's room, from where the two sit in its relay
        /// network (ms); -1 when unknown.</summary>
        public int GuessedPing(ulong id) => PingBetween(LocalPingLocation(), MemberData(Match, id, "loc"));

        // The people in the room who could run it, with what the host needs to
        // rank them. Our own fitness is the live value; everyone else's is what
        // they published.
        List<HostElection.Candidate> Candidates(HashSet<ulong> present)
        {
            // R695: a waiting room's spectators are its people too (a room left to them goes to one of them).
            // R697: not once the match runs - it is hosted by a PC that plays in it.
            var watching = Started ? NoSpectators : Spectators;
            var humans = present.Where(id => !BotIdentity.IsBot(id) && (id == Self || Roster.ContainsKey(id) || watching.Contains(id))).OrderBy(id => id).ToList();
            var locations = humans.ToDictionary(id => id, id => id == Self ? LocalPingLocation() : MemberData(Match, id, "loc"));
            var list = new List<HostElection.Candidate>();
            foreach (ulong id in humans)
            {
                int sum = 0, known = 0;
                foreach (ulong other in humans)
                {
                    if (other == id) continue;
                    int ping = PingBetween(locations[id], locations[other]);
                    if (ping >= 0) { sum += ping; known++; }
                }
                list.Add(new HostElection.Candidate
                {
                    Id = id,
                    Fitness = id == Self ? CurrentFitness : ParseScore(MemberData(Match, id, "fit")),
                    BaseFitness = id == Self ? RoomFitness : ParseScore(MemberData(Match, id, "base")),
                    PingMs = known > 0 ? sum / known : -1
                });
            }
            return list;
        }
        // R118 (the skill network test screen): everyone in the match as the
        // election ranks them right now, and the published order of successors.
        public List<HostElection.Candidate> HostCandidates() =>
            Match == 0 ? new List<HostElection.Candidate>() : Candidates(Members(Match));
        public List<ulong> PublishedSuccessors() => HostElection.Decode(Data(Match, "successors"));
        // R533: a player's machine score as the room has it (what the waiting room's election compares), 0 = not
        // measured yet or a bot. A development build's entrance screen shows it on the player's card.
        public int MachineScore(ulong id) =>
            Match == 0 || BotIdentity.IsBot(id) ? 0 : id == Self ? RoomFitness : ParseScore(MemberData(Match, id, "base"));
        // The host-change line (Note) is still on show.
        public bool NoteShowing => Time.realtimeSinceStartup < noteUntil && Note != "";

        static HostElection.Candidate Pick(List<HostElection.Candidate> candidates, ulong id) =>
            candidates.FirstOrDefault(c => c.Id == id);

        // The seated players here, the only ones who can take the host role over. Every PC must reach the same order
        // from the same room data, so our own fitness here is the published one.
        List<HostElection.Candidate> Heirs(HashSet<ulong> present) =>
            present.Where(id => !BotIdentity.IsBot(id) && Roster.ContainsKey(id)).Select(id => new HostElection.Candidate
            { Id = id, Fitness = id == Self ? publishedFit : ParseScore(MemberData(Match, id, "fit")), PingMs = -1 }).ToList();

        // R1052: who is in line for a running match's host role as this PC sees it: the seated players here, and, for
        // PassOverAfter after this PC's Steam last listed them (lastListed), seated players it has stopped listing. Steam's
        // lists differ from PC to PC for a moment (PITFALLS §51): a PC that did not list the next in line for that moment
        // took itself for the next and stepped in beside it (the 12-09 test: three PCs took the match within a second).
        List<HostElection.Candidate> LineHeirs(HashSet<ulong> present, float now)
        {
            var heirs = Heirs(present);
            foreach (ulong id in Roster.Keys)
                if (!present.Contains(id) && !BotIdentity.IsBot(id) && Kept(id, now))
                    heirs.Add(new HostElection.Candidate { Id = id, Fitness = ParseScore(MemberData(Match, id, "fit")), PingMs = -1 });
            return heirs;
        }
        // R1052: this PC's Steam listed the player in the room less than PassOverAfter ago.
        bool Kept(ulong id, float now) => lastListed.TryGetValue(id, out float seen) && now - seen < PassOverAfter;

        // R1052: a host the match was handed to in the match (not at its start, when every PC loads) that has not said it
        // took the role - its "claim" is not the number on record - PassOverAfter after this PC followed it, and that this
        // PC does not hear either: the PC is gone though Steam still lists it (it left or died a moment before the role
        // reached it). FollowHost replaces it as a host that went silent, without waiting out MigrationGrace.
        bool NeverAnswered(float now) =>
            Host != Self && epoch > 1 && hostSilence >= QuietAfter && now - hostSince >= PassOverAfter &&
            ParseInt(MemberData(Match, Host, "claim")) < epoch;

        public void Initialize()
        {
            try
            {
                string appId = EnsureAppId();
                string why = "Packsize/DllCheck";
                var result = Packsize.Test() && DllCheck.Test() ? SteamAPI.InitEx(out why) : ESteamAPIInitResult.k_ESteamAPIInitResult_FailedGeneric;
                if (result != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
                {
                    // Steam's own reason goes to the log (Player.log in a build): before R523 a build refused for a
                    // missing App ID only ever said "log in", with nothing in the log.
                    Error = InitFailure(result, appId);
                    Debug.LogWarning("[ChessFight] Steam 초기화 실패: " + result + " · App ID " + appId + " · " + why);
                    return;
                }
                Online = true; Self = SteamUser.GetSteamID().m_SteamID;
                SteamNetworkingUtils.InitRelayNetworkAccess();
                callbacks.Add(Callback<LobbyChatMsg_t>.Create(OnChat));
                callbacks.Add(Callback<GameLobbyJoinRequested_t>.Create(c => JoinParty(c.m_steamIDLobby.m_SteamID)));
                callbacks.Add(Callback<LobbyInvite_t>.Create(c => ReceiveInvite(c.m_ulSteamIDUser, c.m_ulSteamIDLobby)));
                // R538: Steam's word on the match this player may come back to (RequestLobbyData): gone, or still there.
                callbacks.Add(Callback<LobbyDataUpdate_t>.Create(c =>
                {
                    if (c.m_ulSteamIDMember != c.m_ulSteamIDLobby) return;
                    if (c.m_ulSteamIDLobby == rejoinMatch) rejoinGone = c.m_bSuccess == 0;
                    HeardOf(c.m_ulSteamIDLobby, c.m_bSuccess != 0);   // R1223: and on the room of a booking
                }));
                // "Join game" on a friend in the Steam friends list, while we are running.
                callbacks.Add(Callback<GameRichPresenceJoinRequested_t>.Create(c =>
                { ulong target = ParseConnect(c.m_rgchConnect); if (target != 0 && target != Party) JoinParty(target); }));
                ulong lobby = ParseConnect(string.Join(" ", Environment.GetCommandLineArgs()));
                if (lobby != 0) { JoinParty(lobby); return; }
                CreateParty();
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is BadImageFormatException || ex is EntryPointNotFoundException)
            { Error = Loc.F("Steamworks 플러그인을 불러오지 못했습니다: {0}", ex.Message); }
        }

        const string AppIdFile = "steam_appid.txt";

        // R523: Steam takes the App ID from SteamAppId in the environment (Steam sets it when it starts a game), else
        // from a steam_appid.txt beside the game. The Editor runs in the project root, next to that file; a player
        // started outside Steam had neither, since Unity's own Build never copies the file (Steamworks.NET's build step
        // neither). Steam then refused with "No appID found" while it was running and logged in, so the build looked as
        // if it never saw the login. With neither, SteamAppId is set here, before the init: from the file next to the
        // exe, else DevAppId (Steam reads the variable even with its library already loaded). Once the game has a real
        // App ID and ships through Steam, a copy started outside Steam should be sent through Steam instead
        // (SteamAPI.RestartAppIfNecessary). Returns the App ID Steam is going to use, for the messages.
        static string EnsureAppId()
        {
            string id = Environment.GetEnvironmentVariable("SteamAppId");
            // R1226: the submission under its own App ID never falls back to a file or to the test one.
            if (SteamEdition.ThroughSteam)
            {
                id = SteamEdition.AppId.ToString();
                Environment.SetEnvironmentVariable("SteamAppId", id);
            }
            if (!string.IsNullOrEmpty(id)) return id;
            id = ReadAppId(Path.Combine(Directory.GetCurrentDirectory(), AppIdFile));
            if (id != null) return id;
            // Application.dataPath is <exe folder>/<name>_Data in a player.
            string exeFolder = string.IsNullOrEmpty(Application.dataPath) ? null : Path.GetDirectoryName(Application.dataPath);
            id = (exeFolder != null ? ReadAppId(Path.Combine(exeFolder, AppIdFile)) : null) ?? DevAppId.ToString();
            Environment.SetEnvironmentVariable("SteamAppId", id);
            return id;
        }

        // The App ID written in a steam_appid.txt, or null when the file is missing or holds no App ID.
        static string ReadAppId(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                string text = File.ReadAllText(path).Trim();
                return uint.TryParse(text, out uint id) && id != 0 ? id.ToString() : null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return null; }
        }

        // What the player is told when Steam refuses to start, by Steam's reason.
        static string InitFailure(ESteamAPIInitResult result, string appId) =>
            result == ESteamAPIInitResult.k_ESteamAPIInitResult_VersionMismatch
                ? Loc.T("Steam 클라이언트가 이 게임보다 오래되었습니다. Steam을 업데이트한 뒤 다시 연결하세요.")
                : SteamEdition.On ? Loc.T("Steam 초기화 실패. Steam을 실행하고 로그인한 뒤 다시 연결하세요.")   // R1226 (43): the number is no player's business
                : Loc.F("Steam 초기화 실패. Steam을 실행하고 로그인한 뒤 다시 연결하세요. (App ID {0})", appId);

        // Steam has to be running before Play starts. Without this the only way out
        // of a failed init was to stop and re-enter Play mode.
        public void Retry()
        {
            if (disposed || Online) return;
            Error = ""; Status = Loc.T("Steam 연결 중...");
            Initialize();
        }

        public void Tick()
        {
            if (!Online || disposed) return;
            NoteStall();   // (R1197: before the answers are taken)
            SteamAPI.RunCallbacks();
            ReadKnown();
            float now = Time.realtimeSinceStartup;
            if (invites.Count > 0) invites.RemoveAll(i => now - i.At > InviteLasts || i.Lobby == Party);
            if (pending && now > deadline) { generation++; pending = false; if (!GaveUpCall(now)) Fail(Loc.T("Steam 응답이 없습니다. 다시 시도하세요.")); }
            if (now < nextPoll) return;
            nextPoll = now + .25f;
            StepLeaving(now);   // (R1150, SteamSession.Leave.cs)
            if (!SteamUser.BLoggedOn()) { partyGoneSince = yardGoneSince = -1; WaitOutLogoff(now); return; }
            loggedOffSince = -1; logoffLeft = false;
            KeepPartyRoom(now);   // (R1197, SteamSession.Answers.cs)
            // R533: the manager put this player (its party) out of the waiting room. Before the party's own route: a
            // member would otherwise follow its leader out without ever being told why.
            if (Match != 0 && !Started && KickedIds(Match).Contains(Self)) Fail(Loc.T(KickedMessage));
            // R695 (the user 2026-11-17: after closing the game with a room open, the next start said "Steam 방을 만들지
            // 못했습니다: k_EResultTimeout" and stood without a party): a party Steam failed to make is made again,
            // a little later each time, instead of waiting for the player to press something.
            if (Party == 0 && Match == 0 && !pending && !Searching)
            {
                if (partyRetryAt < 0) { partyRetryAt = now + partyRetryWait; }
                else if (now >= partyRetryAt)
                {
                    partyRetryAt = -1; partyRetryWait = Math.Min(partyRetryWait * 2f, PartyRetryMax);
                    Diagnose("파티 방을 다시 만듦");
                    Status = Loc.T("파티를 다시 만드는 중...");
                    CreateParty();
                }
            }
            else if (Party != 0) { partyRetryAt = -1; partyRetryWait = PartyRetryFirst; }
            PollParty();
            if (Match != 0) PollMatch(now);
            StepWay();        // (R1223, SteamSession.Rooms.cs)
            NoteStart(now);   // (R1197: Player.log)
            TrackRejoin(now);
            PublishNick();
            PublishVoice();
            PublishPlaying();
            PublishPenalty();
            FollowChat();
            UpdatePresence();
            StepReach(now);   // (R1230, SteamSession.Distance.cs)
            StepRematch(now);   // R1157: the result's 다시 매칭, once this PC (and its party) is out of the match
            if (Searching && Match == 0 && !pending && now >= nextSearch)
            { if (way == Way.Quick) StepQuick(now); else SearchOn(now); }   // (R1197: Search, or a rest from joining)
            // A party seated in a waiting room periodically tries an older room. This
            // converges simultaneous room creation without dismantling occupied rooms.
            // R503 [7]: not a room the party came to by its number: it asked for that one.
            // R1011 (gap D of the 12-05 load simulation): any seated party's leader, not only a host alone with its own
            // party - rooms that two or more parties had come to never came together (MayMoveParty, Search).
            // R1037 (gaps I and K of the 12-09 load simulation): only out of a room that stands still - the same people
            // for GatherQuiet, nobody in Steam's room waiting for a seat, not changing hands (RoomSettled). A party used to
            // walk out of a room of eleven for an older one in the very moment its own filled, and the room started with
            // the leavers among its starters.
            int people = Match != 0 && !Started ? PeopleIn(Match) : -1;
            if (Match != staleRoom || people != stalePeople)
            { staleRoom = Match; stalePeople = people; roomChangedAt = now; staleAt = now + StaleAfter + UnityEngine.Random.Range(0f, StaleSpread); }
            // (R1197: a party that may not join for a while stays where it is, JoinsRest.)
            if (MayMoveParty && !JoinsRest && !pending && now > mergeAt && now - roomChangedAt >= GatherQuiet && RoomSettled)
            { mergeAt = now + 8; Search(true); }
            // R1037 (gap I): a room that has stood unchanged for StaleAfter (and a little more, different for each party, so
            // one goes at a time - its going changes the room and starts the others' clocks again) and is neither full nor
            // this party's alone lets the party go sideways: into any other room that seats it, even one with fewer
            // people. Leftover parties that could have made full matches sat in rooms that never changed - {2,2,2 | 3,2},
            // {2,2 | 3} and {6} for ten minutes: two 6 대 6 matches' worth - because gathering only ever goes one way.
            else if (now > staleAt && !JoinsRest && !pending && MayMoveParty && RoomSettled && people > queuedMembers.Length && people < 2 * RoomSize)
            { staleAt = now + StaleAfter + UnityEngine.Random.Range(0f, StaleSpread); mergeAt = now + 8; Search(true, true); }
            // R1223: the public rooms: a booking, a room 빠른 입장 opened, the list on the screen.
            StepBooking(now);
            StepGather(now);
            StepBrowse(now);
            // R918: the practice yard's own room (the waiting room), after the match's: its search waits for the match's.
            PollYard(now);
        }

        // R503 [9]: Steam's connection dropping for a moment threw the player out of a live match at once (a host
        // handed it on), and Cancel ran again on every poll while it lasted (a party member wrote a new "cancel"
        // each time). A drop is waited out for LogoffGrace. Nothing is read from the rooms meanwhile: what Steam
        // shows of them is out of date, and a host or a successor must not act on it. A longer drop leaves, once.
        void WaitOutLogoff(float now)
        {
            if (loggedOffSince < 0) loggedOffSince = now;
            if (now - loggedOffSince < LogoffGrace) { Status = Loc.T("Steam 연결이 잠시 끊겼습니다. 다시 연결되기를 기다리는 중..."); return; }
            if (logoffLeft) return;
            logoffLeft = true;
            // R809 (the 11-23 build test: Steam was still signing in at start, the party came back by itself 35 s later
            // while the screen said to restart): Tick makes the party again once Steam is back (R695) and that clears
            // this line, so it says so instead of asking for a restart.
            Quit($"Steam 연결이 {LogoffGrace:0}초 넘게 끊겨 나감"); Error = Loc.T(LoggedOffMessage);
        }
        const string LoggedOffMessage = "Steam 연결이 끊겼습니다. 다시 연결되면 저절로 이어집니다(Steam 로그인을 확인하세요).";

        public void CreateParty()
        {
            if (!Online || Busy) return;
            LeavePartyInternal();
            CreateLobby(false);
        }
        void CreateLobby(bool match)
        {
            int op = ++generation; pending = true; deadline = Time.realtimeSinceStartup + 20;
            string room = RoomWord(match); calling = room + " 만들기"; asking = Asked.Make; float asked = calledAt = Counted(makeTimes); if (match) matchingRooms++;
            string why = JoinsRest ? Resting : "찾은 방이 없음";
            var call = CallResult<LobbyCreated_t>.Create(); calls.Add(call);
            // R1223: a room for the public list is one that searches find and friends do not see (SteamSession.Rooms.cs).
            bool listed = match && privateRoom && madeListed;
            var type = match && !privateRoom ? ELobbyType.k_ELobbyTypePublic : listed ? ELobbyType.k_ELobbyTypeInvisible : ELobbyType.k_ELobbyTypePrivate;
            call.Set(SteamMatchmaking.CreateLobby(type, !match ? 6 : listed ? PublicRooms.MemberLimit : privateRoom ? 12 + SpectatorSeats : 12), (c, failed) =>
            {
                calls.Remove(call); call.Dispose();
                if (!disposed) AnsweredMake(room, failed, c.m_eResult, asked);
                if (disposed || op != generation) { if (!failed && c.m_eResult == EResult.k_EResultOK) SteamMatchmaking.LeaveLobby(Id(c.m_ulSteamIDLobby)); return; }
                AnswerCame(Asked.Make);
                if (failed || c.m_eResult != EResult.k_EResultOK)
                {
                    if (!match || !MakeLater()) Fail(Loc.F("Steam 방을 만들지 못했습니다: {0}", c.m_eResult));   // R1197: random matching tries again
                    return;
                }
                if (match) MadeRoom();
                ulong lobby = c.m_ulSteamIDLobby;
                Set(lobby, "protocol", Protocol); Set(lobby, "build", Build); Set(lobby, "kind", match ? "match" : "party");
                if (!match)
                { Party = lobby; partyOwner = Self; Set(Party, "mark", Guid.NewGuid().ToString("N")); Set(Party, "route", "idle"); Set(Party, "mode", GameModes.Default.Key); Set(Party, "size", MatchFormat.Format(DefaultMatchSize)); Status = Loc.T("파티 준비 완료. 친구를 초대하거나 매칭을 시작하세요."); Error = carriedError ?? ""; carriedError = null; }
                else
                {
                    Match = lobby; Host = Self; admitted = true; Started = false; ResetHostState(); doorOf = lobby;
                    // R962: a room matchmaking made seats what its maker's party picked; a room a player made seats six,
                    // or (R1009) what its maker picked on the mode screen's 방 생성 card.
                    reservations.Clear(); reservations.Size = privateRoom ? MadeRoomSize : queuedSize;
                    // R1011: a room matchmaking made moves whole parties across to seat a newcomer; a room a player made
                    // keeps the sides its players picked.
                    reservations.Rebalance = !privateRoom;
                    spectators.Clear(); spectatorSince.Clear();
                    // R1023: a room of one's own seats what its maker picked even for a party bigger than a side (its
                    // spectators' seats are not counted in the size, MatchFormat.RoomFit) - such a party is seated apart at
                    // once, as one joining it would be.
                    if (!reservations.Reserve(Self, PartyMark, ticket, queuedMembers, Time.realtimeSinceStartup, out _) && privateRoom)
                        SeatApart(Self, new Request { kind = "reserve", ticket = ticket, party = PartyMark, members = queuedMembers }, Time.realtimeSinceStartup);
                    Set(Match, "host", Self.ToString()); Set(Match, "phase", "waiting"); Set(Match, "mode", queuedMode);
                    // R1257: the room's mode's word on 폰 러쉬 추가판 (RoomPlus), whatever the maker's own switch says.
                    Set(Match, "plus", GameModes.PawnRushPlusMode(queuedMode) ? "1" : "0");
                    Set(Match, "size", MatchFormat.Format(reservations.Size));
                    // R644: the waiting room's hosts are numbered from 1, and each says which number it holds.
                    wepoch = ownWClaim = 1; Set(Match, "wepoch", "1");
                    SteamMatchmaking.SetLobbyMemberData(Id(Match), "wclaim", "1");
                    // R533: whoever makes the room manages it (start, kick, hand over), whichever PC comes to host it.
                    Set(Match, "manager", Self.ToString()); Manager = lastManager = Self;
                    // A waiting room takes players until it starts; after that it takes
                    // back only its own players who left (R538, Starters).
                    // R693: when the room was made, for the start a public room gives itself (QuickStartDue).
                    Set(Match, "born", ((long)ServerNow()).ToString(CultureInfo.InvariantCulture));
                    TellNear();   // (R1230, SteamSession.Distance.cs)
                    Set(Match, "private", privateRoom ? "1" : "0"); Set(Match, "open", "1");
                    if (privateRoom && madeTitle != "") Set(Match, "title", madeTitle);   // R1223
                    if (listed) Set(Match, "listed", "1");
                    PublishRoster();
                    if (MatchFixes.SplitRooms && !privateRoom) Set(Match, "part", RandomPart());   // R1197 (Search)
                    CameIn(privateRoom);
                    CallParty(); mergeAt = Time.realtimeSinceStartup + 6;
                    PublishListing(Time.realtimeSinceStartup);
                    if (way == Way.Quick) OpenedQuickRoom();
                    Diagnose(listed ? "공개방을 만듦" : privateRoom ? "비공개 방을 만듦" : $"대기실을 만듦({why})");
                    SessionChanged?.Invoke();
                }
            });
        }

        // Only the leader picks the mode, and only while the party is idle: the
        // mode is frozen with the queue for the whole search. Any mode this build
        // knows is accepted; whether it can be played yet is the lobby's call.
        public bool SetMode(string key)
        {
            if (!Online || !IsLeader || Busy || GameModes.Find(key) == null) return false;
            if (CanRejoin) { Error = Loc.T(RejoinFirstMessage); return false; }
            Set(Party, "mode", key);
            return true;
        }

        // R962: only the leader picks the size, and only while the party is idle (it is frozen with the queue). A size
        // the rules do not offer, or one the party does not fit in, is not taken.
        public bool SetSize(int size)
        {
            if (!Online || !IsLeader || Busy || !MatchFormat.Allowed(size, AllowPublicBots)) return false;
            if (CanRejoin) { Error = Loc.T(RejoinFirstMessage); return false; }
            if (size < Members(Party).Count + PartyBots) return false;
            Set(Party, "size", MatchFormat.Format(size));
            return true;
        }

        // Only the leader decides the party's bot count, and only while the party
        // is idle: queuedMembers is frozen for the whole search.
        public void SetPartyBots(int count)
        {
            if (!Online || !IsLeader || Busy) return;
            PartyBots = Math.Max(0, Math.Min(count, MaxPartyBots));
        }

        // Host-side filler so one machine can exercise a full 12-pawn room.
        public void FillRoomWithBots()
        {
            if (!CanUseRoomBots) return;
            if (!IsHost) { Ask("fill"); return; }
            FillNow();
        }
        void FillNow()
        {
            if (!RunsRoom) return;
            int seats = 2 * reservations.Size;
            for (int guard = 0; guard < 12 && reservations.Count < seats; guard++)
            {
                int room = seats - reservations.Count;
                int free = Math.Max(reservations.Size - reservations.Used(0), reservations.Size - reservations.Used(1));
                int size = Math.Min(Math.Min(room, free), reservations.Size);
                if (size <= 0) break;
                // Offset past the leader's own party bots so identifiers never repeat.
                if (!reservations.ReserveBots(Self, BotIdentity.Fill(Self, size, NextFillerIndex()), Time.realtimeSinceStartup, out _)) break;
            }
            PublishRoster();
        }
        // One filler bot on whichever team has room; a public room that reaches
        // twelve this way starts on its own like any full room.
        public bool AddRoomBot()
        {
            if (!CanAddRoomBot) return false;
            if (!IsHost) { Ask("addbot"); return true; }
            return AddRoomBotNow();
        }
        bool AddRoomBotNow()
        {
            if (!RunsRoom || reservations.Count >= 12) return false;
            if (!reservations.ReserveBots(Self, BotIdentity.Fill(Self, 1, NextFillerIndex()), Time.realtimeSinceStartup, out _)) return false;
            PublishRoster();
            return true;
        }
        public void ClearRoomBots()
        {
            if (!ManagesRoom) return;
            if (!IsHost) { Ask("clearbots"); return; }
            ClearRoomBotsNow();
        }
        void ClearRoomBotsNow()
        {
            if (!RunsRoom) return;
            reservations.RemoveFillerBots(); PublishRoster();
        }
        public bool AddTestBot(int team)
        {
            if (!CanAddTestBot(team)) return false;
            if (!IsHost) { Ask("addtest", 0, team); return true; }
            return AddTestBotNow(team);
        }
        bool AddTestBotNow(int team)
        {
            if (!RunsRoom || !privateRoom || team < 0 || team > 1 || reservations.Used(team) >= reservations.Size) return false;
            if (!reservations.ReserveBots(Self, BotIdentity.Fill(Self, 1, NextFillerIndex()), Time.realtimeSinceStartup, team, out var group)) return false;
            // Filler bots have no asynchronous Steam arrival to wait for.
            group.Committed = true;
            PublishRoster();
            return true;
        }
        public bool RemoveTestBot(int team)
        {
            if (!CanEditTestBots || team < 0 || team > 1 || TestBots(team) <= 0) return false;
            if (!IsHost) { Ask("removetest", 0, team); return true; }
            return RemoveTestBotNow(team);
        }
        bool RemoveTestBotNow(int team)
        {
            if (!RunsRoom || !privateRoom || team < 0 || team > 1 || !reservations.RemoveFillerBot(team)) return false;
            PublishRoster();
            return true;
        }
        int NextFillerIndex()
        {
            int next = BotIdentity.MaxPerParty;
            foreach (var g in reservations.Groups)
                foreach (ulong id in g.Members)
                    if (BotIdentity.IsBot(id) && BotIdentity.Index(id) >= next) next = BotIdentity.Index(id) + 1;
            return next;
        }

        // Kept as an escape hatch. The in-game friend list is the normal path: the
        // overlay renders at its own resolution and hides presence behind a search box.
        public void Invite()
        {
            if (Party != 0 && !Busy) SteamFriends.ActivateGameOverlayInviteDialog(Id(Party));
        }

        // A snapshot of the friend list, most invitable first. Steam is polled here
        // rather than cached: presence changes while the panel is open.
        public List<FriendInfo> Friends()
        {
            var list = new List<FriendInfo>();
            if (!Online) return list;
            uint appId = SteamUtils.GetAppID().m_AppId;
            int count = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
            for (int i = 0; i < count; i++)
            {
                var id = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
                if (id.m_SteamID == 0 || id.m_SteamID == Self) continue;
                var state = SteamFriends.GetFriendPersonaState(id);
                // The app id is the low 24 bits of a game id; comparing it avoids
                // depending on the exact shape of CGameID.AppID().
                bool here = SteamFriends.GetFriendGamePlayed(id, out FriendGameInfo_t game) &&
                            (uint)(game.m_gameID.m_GameID & 0xFFFFFF) == appId;
                list.Add(new FriendInfo
                {
                    Id = id.m_SteamID,
                    Name = StreamerMode.Name(id.m_SteamID, SteamName(id.m_SteamID, true), false),   // R792
                    // Our own Rich Presence line, only meaningful inside this game.
                    Detail = here ? SteamFriends.GetFriendRichPresence(id, "status") : "",
                    Presence = here ? FriendPresence.InGame
                             : state == EPersonaState.k_EPersonaStateOffline ? FriendPresence.Offline
                             : state == EPersonaState.k_EPersonaStateOnline ? FriendPresence.Online
                             : FriendPresence.Away
                });
            }
            list.Sort((a, b) =>
            {
                int byPresence = b.Presence.CompareTo(a.Presence);
                return byPresence != 0 ? byPresence
                     : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        // Sends the Steam invite straight to one friend, no overlay. The receiving
        // client already handles it through GameLobbyJoinRequested_t.
        public bool InviteToParty(ulong friend)
        {
            if (!Online || Party == 0 || friend == 0 || Busy) return false;
            return SteamMatchmaking.InviteUserToLobby(Id(Party), Id(friend));
        }
        // R529: an invite came in (LobbyInvite_t). One per sender and per party, the newest last.
        void ReceiveInvite(ulong from, ulong lobby)
        {
            if (lobby == 0 || lobby == Party || from == Self) return;
            if (TakesInviteFrom != null && !TakesInviteFrom(from))
            {
                Debug.Log($"[ChessFight] 파티 초대 무시(설정): {PlayerLog.Who(from, Name(from), true)}");
                return;
            }
            float now = Time.realtimeSinceStartup;
            invites.RemoveAll(i => i.Lobby == lobby || i.From == from);
            invites.Add(new PartyInvite { From = from, Lobby = lobby, At = now });
            while (invites.Count > InvitesKept) invites.RemoveAt(0);
            Chat.Add(ChatChannel.Party, 0, "", Busy ? Loc.F("{0} 님이 파티에 초대했어요. 끝나고 로비에서 수락할 수 있어요.", Name(from)) : Loc.F("{0} 님이 파티에 초대했어요. 로비에서 수락할 수 있어요.", Name(from)),
                     true, false, now);
            Debug.Log($"[ChessFight] 파티 초대 받음: {PlayerLog.Who(from, Name(from), true)} → 파티 {lobby}");
        }

        // 수락: into that party (JoinParty says why not, as an Error, while matching or in a match).
        public void AcceptInvite(ulong lobby)
        {
            // (R1150: one that is refused now - matching, a match, the middle of a cancel - stays on its card, to be taken once that is
            // over. It went with the refusal: told to call off first, a player had nothing left to accept when it had)
            if (!Busy) invites.RemoveAll(i => i.Lobby == lobby);
            JoinParty(lobby);
        }

        public void DeclineInvite(ulong lobby)
        {
            invites.RemoveAll(i => i.Lobby == lobby);
            if (joinAfterLeaving == lobby) joinAfterLeaving = 0;   // R1150: accepted in the middle of a cancel, and thought better of
        }

        public const string JoinBusyMessage = "다른 파티에 들어가려면 먼저 매칭이나 경기를 취소하세요.";

        // R1150: that refusal goes with the matching or the match it was about. (Left standing it came up once more as the invite was
        // accepted after the cancel it asks for, and in the lobby after a whole match.)
        void ForgetJoinRefusal() { if (Error == Loc.T(JoinBusyMessage)) Error = ""; }

        public void JoinParty(ulong lobby)
        {
            // R504: an invite to the party this PC is already in (an old one accepted from Steam) changes nothing. It used
            // to leave the party and join it again: a leader handed the lead to a member on the way out.
            if (Online && lobby != 0 && lobby == Party) return;
            Error = "";   // R1150: a new try - what the last one said is over (the lobby shows what stands here right after the press)
            // R1150: once the matching is called off. Not a player with a party: a leader's word that it is off ("idle") is lost
            // when it leaves the party in the same moment, and the rest stayed in the waiting room and went into its match without
            // it. It is told to call off first, as ever, and the invite stays on its card.
            if (Online && lobby != 0 && Leaving && PartyMembers.Length < 2) { joinAfterLeaving = lobby; return; }
            if (!Online || Busy || lobby == 0) { Error = Loc.T(JoinBusyMessage); return; }
            LeavePartyInternal();
            Join(lobby, true);
        }
        void Join(ulong lobby, bool party)
        {
            if (!party && IsLeader) ticket = Guid.NewGuid().ToString("N");
            int op = ++generation; pending = true; deadline = Time.realtimeSinceStartup + 20; joining = lobby;
            string room = RoomWord(!party); calling = room + " 입장"; asking = Asked.Join; float asked = calledAt = Counted(joinTimes); if (!party) matchingJoins++;
            var call = CallResult<LobbyEnter_t>.Create(); calls.Add(call);
            call.Set(SteamMatchmaking.JoinLobby(Id(lobby)), (c, failed) =>
            {
                calls.Remove(call); call.Dispose();
                if (!disposed) AnsweredJoin(room, failed, c.m_EChatRoomEnterResponse, asked);
                bool success = !failed && c.m_EChatRoomEnterResponse == (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess;
                // (R1197: the answer to a call given up can come once this PC sits in that very room by a later one, or is on its way in.)
                if (disposed || op != generation) { if (success && !(MatchFixes.MendHoles && (lobby == Match || lobby == Party || lobby == joining))) SteamMatchmaking.LeaveLobby(Id(lobby)); return; }
                AnswerCame(Asked.Join); joining = 0;
                // R1197: "too many joins" is a word about this PC, not about the room.
                bool limited = MatchFixes.RestAfterLimit && TooMany(failed, c.m_EChatRoomEnterResponse);
                string problem = success ? Incompatibility(lobby, party ? "party" : "match") : Loc.T(limited ? TooManyJoinsMessage : "방이 가득 찼거나 닫혔습니다.");
                // R1183: random matching asks for rooms that are not private (Search). One that calls itself private once this PC
                // is in it was changed on purpose: the party would play it by its maker's rules and course (RoomRules, RoomCourse).
                if (problem == null && !party && IsLeader && Searching && !privateRoom && Data(lobby, "private") == "1") problem = "매칭으로 찾은 방이 방 생성 방으로 바뀌어 있음";
                if (problem == null && !party) problem = NotForUs(lobby);   // R1223: a room of the public list that has started, or left the list
                if (problem != null)
                {
                    Diagnose($"{(party ? "파티" : "방")} {lobby}에 못 들어감: {problem}");
                    if (success) SteamMatchmaking.LeaveLobby(Id(lobby));
                    if (!party && IsLeader && Searching && !privateRoom)
                    {
                        // R1183: nor is it tried again for a while: the search finds it as it wants to be found, and one room
                        // that turned each time somebody came in kept them from all others, and from making one of their own.
                        if (success) avoidRooms[lobby] = Time.realtimeSinceStartup + AvoidRoomFor;
                        nextSearch = Time.realtimeSinceStartup + UnityEngine.Random.Range(1f, 3f);
                        if (limited) { RestAndMake(); return; }
                        // R1037 (gap J): this many refused in a row - the rest of the list is as stale; search again soon.
                        if (++refusals >= RefusalsBeforeSearch && candidates.Count > 0)
                        {
                            candidates.Clear(); refusals = 0; nextSearch = Time.realtimeSinceStartup + UnityEngine.Random.Range(0.3f, 1f);
                            if (MatchFixes.MendHoles) return;   // R1197: "soon" - TryCandidate, its list empty, wrote 1 to 3 s over it
                        }
                        TryCandidate();
                    }
                    // The old party is already left; a fresh solo party keeps the
                    // player usable, and the reason survives its creation.
                    else if (party) { Error = carriedError = problem; CreateParty(); }
                    else if (TurnedAway(lobby, problem, limited)) { }   // R1223: 빠른 입장 tries the next room, a booking goes on
                    else if (!success && !failed && c.m_EChatRoomEnterResponse == (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseFull && FollowAgain(lobby)) { }
                    else if (limited && FollowAgain(lobby)) followRetryAt += RestFollow;   // R1197
                    else Fail(problem);
                    return;
                }
                if (!party) { followRetryRoom = 0; followRetryAt = 0; mergeAt = Time.realtimeSinceStartup + 6; }
                rests = 0;   // (R1197: a join that worked, StartRest)
                if (party)
                {
                    Party = lobby; partyOwner = Owner(Party); cancelledFollower = false;
                    Status = Loc.T("파티에 참가했습니다."); Error = "";
                }
                else
                {
                    Match = lobby; ulong.TryParse(Data(Match, "host"), out ulong host); Host = host; ResetHostState();
                    // Coming into a started match (back to our seat, R538): its host record
                    // is ours from the start, so it is not reported as a change of host.
                    if (Live(Match))
                    {
                        epoch = ParseInt(Data(Match, "epoch"));
                        // R1197: the record can name this very PC: the start gave it the match while Steam was letting it in behind
                        // its leader. It takes the role as one that is handed it does (ChangeHost). Without the room's roster it
                        // wrote an empty one, and everybody was thrown out of the match.
                        if (MatchFixes.MendHoles && IsHost)
                        {
                            ReadRoster();
                            ownClaim = epoch;
                            SteamMatchmaking.SetLobbyMemberData(Id(Match), "claim", ownClaim.ToString(CultureInfo.InvariantCulture));
                        }
                    }
                    // R644: a waiting room's host record is numbered as well.
                    else wepoch = Math.Max(1, ParseInt(Data(Match, "wepoch")));
                    admitted = seenRoster = false; Started = false; privateRoom = Data(Match, "private") == "1";
                    if (MatchFixes.MendHoles) Error = "";   // (what a member's last try failed of: it sits with its party again)
                    CameIn(rejoining ? Match == ownRoom : IsLeader && Searching ? joinedByNumber : ParseId(Data(Party, "own")) == Match);
                    deadline = Time.realtimeSinceStartup + (way == Way.Quick ? 8 : 28); nextRequest = 0;   // (R1223: 빠른 입장 has other rooms to go to)
                    answerBy = Time.realtimeSinceStartup + AnswerWait;
                    // R1138: a waiting room's record can still name this PC its host: it left the room a moment ago and what it
                    // wrote on its way out was lost, or is on its way. It takes the role as one that is handed it does
                    // (ChangeWaitingHost; EnterRound, R1134) until the next host's record or claim reaches it. With no books
                    // it answered nobody, and closed the room under everybody once Steam gave it the room.
                    if (IsHost && !Live(Match))
                    {
                        ReadRoster();
                        adoptReservations = true;
                        ownWClaim = wepoch;
                        SteamMatchmaking.SetLobbyMemberData(Id(Match), "wclaim", ownWClaim.ToString(CultureInfo.InvariantCulture));
                    }
                    // R503 [7]: a public room's number is no way round M6 (public matches are people only).
                    if (joinedByNumber && !privateRoom && BotsBlockPublicMatch) { Fail(Loc.T(BotsInPublicMessage)); return; }
                    // R533: nor round a matchmaking stop (LeavePenalty).
                    if (joinedByNumber && !privateRoom && PenaltyBlock() != null) { Fail(PenaltyBlock()); return; }
                    Diagnose(Live(Match) ? "진행 중인 경기 방에 들어감(자리 요청 전)" : "대기실에 들어감");
                    NoteRoomAway();   // (R1230)
                    SessionChanged?.Invoke();
                }
            });
        }

        // `roomSize` (R1009, the user 12-05: "친구끼리 6대6을 할 수도 있고 4대4 이런식으로 다양하게"): a room of one's own
        // seats that many a side - the lobby's 방 생성 card picks three to six - never fewer than the party with its bots
        // (MatchFormat.Fit); 0 seats TeamReservations.TeamSize, as every room a player made did before.
        public void FindMatch(bool privateTest = false, int roomSize = 0)
        {
            if (!Online || !IsLeader || Busy) return;
            madeRoomSize = privateTest ? roomSize : 0;
            madeTitle = privateTest ? nextTitle : ""; madeListed = privateTest && nextListed;   // (R1223, MakeRoom)
            if (CanRejoin) { Error = Loc.T(RejoinFirstMessage); return; }
            if (PartyStillPlaying) { Error = Loc.T(PartyPlayingMessage); return; }
            if (!privateTest && BotsBlockPublicMatch)
            { Error = Loc.T(BotsInPublicMessage); return; }
            // R533 (rule 3): a deserter's matchmaking is stopped for a while, and its party's with it.
            if (!privateTest && PenaltyBlock() != null) { Error = PenaltyBlock(); return; }
            // R1011 (the user 12-05: "소드 파이트는 4대4 고정"): a mode played at one size (Sword Fight, four a side) takes no
            // party bigger than a side into random matching - a party is never split, and a room of five or six a side
            // waited for another party just as big (gap D of the 12-05 load simulation). 방 생성 still seats it.
            if (!privateTest && TooBigForMode) { Error = Loc.F(MatchFormat.TooBigMessage(PartyMode.Key), MatchFormat.MostParty(PartyMode.Key)); return; }
            Error = ""; Searching = true; privateRoom = privateTest; emptySearches = 0; joinedByNumber = false; autoRetries = 0;
            FreshMatching(!privateTest);   // (R1197, SteamSession.Answers.cs)
            FreezeQueue(); ticket = Guid.NewGuid().ToString("N");
            SteamMatchmaking.SetLobbyJoinable(Id(Party), false); Set(Party, "route", "search");
            Status = privateTest ? Loc.T("비공개 테스트 방을 만드는 중...") : Loc.T("파티 전체가 들어갈 자리를 찾는 중...");
            if (privateTest) CreateLobby(true); else { nextSearch = 0; if (!JoinsRest) Search(); }
        }
        public void JoinPrivateMatch(ulong lobby)
        {
            if (!IsLeader || Busy || lobby == 0) return;
            if (PartyStillPlaying) { Error = Loc.T(PartyPlayingMessage); return; }
            if (CanRejoin) { Error = Loc.T(RejoinFirstMessage); return; }
            Error = ""; Searching = true; privateRoom = true; joinedByNumber = true; FreezeQueue(); ticket = Guid.NewGuid().ToString("N");
            SteamMatchmaking.SetLobbyJoinable(Id(Party), false); Set(Party, "route", "search"); Join(lobby, false);
        }
        // 11-11 (the user): while the match this player left still runs, the only way into a game is back into it.
        public const string RejoinFirstMessage = "진행 중인 경기가 있어요. 그 경기로 돌아가거나 끝날 때까지 다른 경기는 할 수 없어요.";
        public const string BotsInPublicMessage = "봇이 있는 파티는 공개 매칭에 들어갈 수 없습니다. 봇을 빼거나 방 생성을 이용하세요.";
        // R1011: the party (with its bots) is bigger than a side of the largest size its mode is matched at (Sword Fight
        // four; Pawn Rush five, R1147).
        public bool TooBigForMode => MatchFormat.TooBig(PartyMode.Key, (Party == 0 ? 1 : Members(Party).Count) + PartyBots);
        // The queue is fixed for the whole search: humans for change detection,
        // humans + bots for the reservation the host has to honour.
        // R1009: the seats a side of the room this PC is making as a room of its own (FindMatch(true, size)).
        int madeRoomSize;
        // R1023 (the user's 12-07 playtest: "관전석은 N대 N에 포함 안되게"): the size picked stands for a party bigger than a
        // side while the rest of it fits the spectators' seats (MatchFormat.RoomFit); before, a party of five picking 3 대 3
        // got a room of 5 대 5.
        int MadeRoomSize => madeRoomSize > 0 ? MatchFormat.RoomFit(madeRoomSize, queuedHumans.Length, queuedMembers.Length - queuedHumans.Length)
                                             : TeamReservations.TeamSize;
        void FreezeQueue()
        {
            queuedHumans = PartyMembers;
            queuedMode = PartyMode.Key;
            PartyBots = Math.Min(PartyBots, Math.Max(0, TeamReservations.TeamSize - queuedHumans.Length));
            queuedSize = PartySize;
            queuedMembers = queuedHumans.Concat(BotIdentity.Fill(Self, PartyBots)).ToArray();
            cancelBaseline.Clear();
            foreach (ulong id in queuedHumans) cancelBaseline[id] = SteamMatchmaking.GetLobbyMemberData(Id(Party), Id(id), "cancel");
        }
        // R1037 (gaps J and I of the 12-09 matchmaking load simulation, SESSION §16). All of it is this PC's own choice of
        // rooms - nothing new is written to a room or read from one.
        // J: every searcher used to walk its search results in the same order (the oldest room first) and Steam's list is a
        // little behind, so the rooms at the head of everyone's list had filled or started by the time most arrived: 95 %
        // of joins were refused and the queue grew without end from about 14 arrivals a second. Now:
        //   - with a few rooms on the list (FewRooms) a party goes to the fullest, the older of equals: few players gather;
        //   - with more it goes to the tightest fit - the room whose largest free block is the smallest that still seats
        //     the party - in a random order among equals, so searchers spread and odd seats get filled;
        //   - after RefusalsBeforeSearch joins refused in a row the rest of the list is out of date: it searches again.
        public const int FewRooms = 4, RefusalsBeforeSearch = 3;
        int refusals;
        IEnumerable<ulong> InOrder(List<ulong> found) =>
            found.Count <= FewRooms ? found.OrderByDescending(PeopleIn).ThenBy(x => x).ToList()
                                    : found.OrderBy(Fits).ThenBy(x => UnityEngine.Random.Range(0f, 1f)).ToList();
        // I: a party seated in a waiting room moves on into room `l` when `l` holds more people, or as many and is the
        // older - one order over all rooms, so two never swap, and a party never leaves a fuller room for an emptier one
        // (R1011 moved only into older rooms holding at least as many as the party's own without it: a party of four left
        // a room of eleven for an older one of seven). And the room it sits in must stand still (Tick, RoomSettled).
        bool Gathers(ulong l)
        {
            int there = PeopleIn(l), here = PeopleIn(Match);
            return there > here || (there == here && l < Match);
        }
        // Nobody stands in Steam's room without a seat yet (the roster would grow), and the room is not on its way to
        // another host (its seats are not written meanwhile, so the count every PC reads stands still while it fills).
        bool RoomSettled => Match != 0 && Owner(Match) == Host && Members(Match).Count <= Roster.Count;
        public const float GatherQuiet = 5f, StaleAfter = 45f, StaleSpread = 27f;
        ulong staleRoom; int stalePeople; float staleAt, roomChangedAt;
        // R1197: since when this matching's searches have listed each room, and for how long one must have stood there (Search).
        public const float LongListed = StaleAfter + StaleSpread;
        readonly Dictionary<ulong, float> roomSeen = new Dictionary<ulong, float>();
        ulong leftSideways;   // (the room this party's last move went sideways out of, or 0)
        void Search(bool merge = false, bool sideways = false)
        {
            // R918: not while the yard's search is on its way (Steam runs one lobby search at a time and drops the older
            // one's answer): the next poll tries again.
            if (!IsLeader || pending || Listing) return;
            float asked = Time.realtimeSinceStartup;
            int op = ++generation; pending = true; deadline = Time.realtimeSinceStartup + 20; listingUntil = deadline + 1;
            SteamMatchmaking.AddRequestLobbyListStringFilter("protocol", Protocol, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter("build", Build, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter("kind", "match", ELobbyComparison.k_ELobbyComparisonEqual);
            // Waiting rooms only. R538: a started match is never offered (its "open" is 0 from the start on): it takes
            // back its own players, and those come by Rejoin, not by a search.
            SteamMatchmaking.AddRequestLobbyListStringFilter("open", "1", ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter("private", "0", ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter("mode", queuedMode, ELobbyComparison.k_ELobbyComparisonEqual);
            // R962: and only rooms of the size the party picked - a room never changes its size.
            SteamMatchmaking.AddRequestLobbyListStringFilter("size", MatchFormat.Format(queuedSize), ELobbyComparison.k_ELobbyComparisonEqual);
            // Steam counts real lobby members; bots only consume our own reservation
            // slots, which the free0/free1 check below enforces.
            SteamMatchmaking.AddRequestLobbyListFilterSlotsAvailable(queuedHumans.Length);
            // R1197: more rooms than Steam lists - this time one part of them (RoomParts).
            bool part = MatchFixes.SplitRooms && manyRooms;
            if (part) SteamMatchmaking.AddRequestLobbyListStringFilter("part", RandomPart(), ELobbyComparison.k_ELobbyComparisonEqual);
            // R1230: the round trip a room may have (SteamSession.Distance.cs). Off: Steam's own near regions, whatever the round trip.
            int reach = LookNow(out bool wide);
            SteamMatchmaking.AddRequestLobbyListDistanceFilter(wide ? ELobbyDistanceFilter.k_ELobbyDistanceFilterFar : ELobbyDistanceFilter.k_ELobbyDistanceFilterDefault);
            SteamMatchmaking.AddRequestLobbyListResultCountFilter(50);
            string what = merge ? "옮길 방" : part ? "매칭 방 한 무리" : "매칭 방"; calling = what + " 검색"; asking = Asked.Search; calledAt = asked; matchingLists++;
            var call = CallResult<LobbyMatchList_t>.Create(); calls.Add(call);
            call.Set(SteamMatchmaking.RequestLobbyList(), (c, failed) =>
            {
                listingUntil = -1;   // R918: the yard's search may go now, whatever came of this one
                calls.Remove(call); call.Dispose();
                if (disposed || op != generation) { if (!disposed) Answered(what + " 검색, 기다리지 않게 된 뒤에 온 답", asked); return; }
                AnswerCame(Asked.Search);
                if (failed) { AnsweredSearch(what, "답을 받지 못함", asked); nextSearch = Time.realtimeSinceStartup + 4; Status = Loc.T("Steam 검색 실패. 다시 시도합니다..."); return; }
                manyRooms = c.m_nLobbiesMatching >= ManyRooms || part && c.m_nLobbiesMatching >= ManyInPart;
                countsKnown |= AnsweredList(what, c.m_nLobbiesMatching, SeatsOf, Match, asked);
                // R1197: whether the head counts may leave a room out this time (StandsFull), and how many that would do they did.
                bool counts = MatchFixes.PassFullRooms && countsKnown && !(merge ? blindMove : blindSearch); int passed = 0;
                var found = new List<ulong>();
                for (int i = 0; i < c.m_nLobbiesMatching; i++)
                {
                    ulong l = SteamMatchmaking.GetLobbyByIndex(i).m_SteamID;
                    if (!roomSeen.ContainsKey(l)) roomSeen[l] = asked;
                    // Waiting rooms merge one way only (Gathers; R1037: into the fuller, the older of equals - it was into
                    // older ones), so two can never swap; a party let go of a room that stood still goes anywhere
                    // (`sideways`). A started match is nobody's to walk into (R538), whatever a stale search result says.
                    if (l == Match || Live(l) || (merge && !sideways && !Gathers(l))) continue;
                    // R1197: nor sideways into a room whose people this one has seats for, every one: they come here (Gathers). A PC
                    // that may not join for a while sits in a room of its own (JoinsRest): nine of ten waited for it in theirs, and
                    // went over to it one by one. But such a PC makes a new room after each try. One that has stood on this party's lists
                    // for LongListed is not coming - its people may not move (a member whose leader's PC died, a room come to by its
                    // number) - and these go there as before.
                    if (sideways && MatchFixes.RestAfterLimit && asked - roomSeen[l] < LongListed && PeopleIn(l) <= 2 * RoomSize - PeopleIn(Match)) continue;
                    // R533: not a room whose manager put one of us out.
                    if (KickedIds(l).Overlaps(queuedHumans)) continue;
                    // R644: nor one this search has just come out of without a seat, or that ended under it (a room
                    // whose owner's PC died stays listed until Steam lets go of it, and took the search back in each time).
                    // R1197: but for the room it went sideways out of, should it be alone where it went: the one that sat there has
                    // just gone to that very room, and nine and one stood apart until this had run out.
                    if (avoidRooms.TryGetValue(l, out float until) && Time.realtimeSinceStartup < until &&
                        !(merge && l == leftSideways && PeopleIn(Match) <= queuedMembers.Length)) continue;
                    // R1230: before the full ones, which are counted (a room left out for its distance is not one of those).
                    if (TooFar(l, reach, wide)) continue;
                    if (counts && StandsFull(l) && !HasUs(l)) { if (Fits(l) >= queuedMembers.Length) passed++; continue; }
                    // R1011: a room that seats the whole party, moving parties across if it must ("fit").
                    if (Fits(l) >= queuedMembers.Length || KeepsOurSeats(l)) found.Add(l);
                }
                if (merge) blindMove = found.Count == 0 && passed > 0; else blindSearch = found.Count == 0 && passed > 0;
                NoteFar(what, found.Count);
                // R1197: nor out of a room that has started, or filled, while the search was on its way (PollMatch comes after
                // this answer and has not seen it yet: MayMoveParty and roomChangedAt go by the last poll).
                if (merge && MatchFixes.MendHoles && (Live(Match) || PeopleIn(Match) >= 2 * RoomSize)) return;
                // (R1037: nor when the room changed while the search was on its way.)
                if (merge && (found.Count == 0 || !MayMoveParty || roomChangedAt > asked || !RoomSettled)) return;
                candidates.Clear(); refusals = 0; foreach (ulong l in NearestFirst(found)) candidates.Enqueue(l);
                if (merge)
                {
                    Diagnose(sideways ? "오래 그대로인 대기실에서 나와 다른 방으로 옮김"
                           : IsHost && reservations.Groups.Count == 1 ? "우리 파티뿐인 대기실을 닫고 사람이 더 모인 방으로 옮김"
                                                                      : "파티를 사람이 더 모인 방으로 옮김");
                    if (sideways) avoidRooms[Match] = Time.realtimeSinceStartup + AvoidRoomFor;
                    leftSideways = sideways && MatchFixes.RestAfterLimit ? Match : 0;
                    LeaveMatchInternal(withParty: true); Set(Party, "route", "search");
                }
                if (candidates.Count > 0) TryCandidate();
                else if (++emptySearches >= 2 && Time.realtimeSinceStartup >= makeAt) CreateLobby(true);
                else nextSearch = Time.realtimeSinceStartup + UnityEngine.Random.Range(1f, 3f);
            });
        }
        // R1011 (gap D of the 12-05 matchmaking load simulation): the largest party a room can still seat whole (room data
        // "fit", TeamReservations.MostThatFits - moving parties across if it must); the free seats a side for a room
        // that has not said. And how many sit in a room (both sides' seats less the free ones).
        static int Fits(ulong l) => int.TryParse(Data(l, "fit"), out int fit) ? fit
            : int.TryParse(Data(l, "free0"), out int a) && int.TryParse(Data(l, "free1"), out int b) ? Math.Max(a, b) : -1;
        static int PeopleIn(ulong l) => int.TryParse(Data(l, "free0"), out int a) && int.TryParse(Data(l, "free1"), out int b)
            ? 2 * MatchFormat.Room(Data(l, "size")) - a - b : 0;
        // R1138: the room holds seats for this very party already ("resv"): it was called off before all of it had come in,
        // and they wait out their 25 s. It has them when it asks again (SeatParty); counted as anyone's they kept it out of
        // a room that was full but for them, and it opened one of its own.
        bool KeepsOurSeats(ulong l)
        {
            string text = Data(l, "resv");
            if (string.IsNullOrEmpty(text) || text.Length > 8000 || !text.Contains(Self.ToString(CultureInfo.InvariantCulture))) return false;
            try
            {
                var kept = JsonUtility.FromJson<ReservationData>(text)?.groups;
                return kept != null && kept.Any(r => r != null && !r.committed && r.leader == Self && r.members != null && r.members.SequenceEqual(queuedMembers));
            }
            catch (ArgumentException) { return false; }
        }
        // A party that sits whole in a public waiting room it found by matching may move on into an older room it fits
        // (R503 merged only a host alone with its own party). One with the room's host or Steam's owner of it in it moves
        // on only from a room nobody else sits in: a host that leaves others behind hands the room on, and under Steam's
        // delays the record it writes on its way out is lost (gap B) - in the R1011 load simulation the next host then
        // held the leavers' seats from the older record, rosters named them in two rooms and rooms started short of full.
        // The other parties move first; the host's is left alone and follows.
        // R1037 (gap L of the 12-09 load simulation): "nobody else" is nobody else in Steam's room, not only on the roster.
        // The roster lists the seated; a party that had come in and was still asking for its seats was not on it, so the
        // host's party saw only itself and left - its last writes were lost (gap B), the newcomers scattered, and the
        // party stood on two rooms' rosters (room 1065 of the R1035 trace).
        bool MayMoveParty => IsLeader && Searching && Match != 0 && !Started && !Leaving && !privateRoom && !joinedByNumber && admitted &&
                             queuedHumans != null && queuedHumans.Length > 0 && queuedHumans.All(id => Roster.ContainsKey(id)) &&
                             (!queuedHumans.Any(id => id == Host || id == Owner(Match)) ||
                              (Roster.Keys.All(id => Array.IndexOf(queuedMembers, id) >= 0) && Members(Match).All(id => id == ghost || lostPeers.Contains(id) || Array.IndexOf(queuedMembers, id) >= 0)));

        // R1011 (gap C of the 12-05 matchmaking load simulation): a member following its party into the room its leader
        // has the party's seats in, turned away by Steam because the room's places are taken for a moment (leaders without
        // seats come in to ask and go again), tries again a moment later for up to FollowRetryFor - the party's seats
        // last 25 s. It used to fail at once, which wrote "cancel" and called the whole party's matching off with
        // "파티원이 취소했습니다." although nobody had. True when it will try again (PollParty, from followRetryAt).
        public const float FollowRetryFor = 20;
        ulong followRetryRoom; float followRetrySince, followRetryAt;
        bool FollowAgain(ulong lobby)
        {
            float now = Time.realtimeSinceStartup;
            if (IsLeader || Party == 0 || rejoining || Route(Party) != lobby.ToString()) return false;
            if (followRetryRoom != lobby) { followRetryRoom = lobby; followRetrySince = now; }
            if (now - followRetrySince > FollowRetryFor) { followRetryRoom = 0; return false; }
            followRetryAt = now + UnityEngine.Random.Range(0.8f, 1.6f);
            Diagnose($"방 {lobby}의 Steam 자리가 잠깐 가득 차 {followRetryAt - now:0.0}초 뒤 다시 들어감");
            return true;
        }

        void TryCandidate()
        {
            if (Match != 0 || pending || !Searching) return;
            if (candidates.Count > 0) Join(candidates.Dequeue(), false);
            else nextSearch = Time.realtimeSinceStartup + UnityEngine.Random.Range(1f, 3f);
        }

        void PollParty()
        {
            if (Party == 0) return;
            // R1197: Steam does not list this PC in its party's room (KeepPartyRoom). Who leads it now, and where it goes, is not
            // about this PC; and with nothing going on there is no matching to call off.
            if (partyGoneSince >= 0) return;
            ulong owner = Owner(Party);
            if (owner != partyOwner)
            {
                partyOwner = owner;
                // A started match goes on whoever leads the party now (R60).
                if (Started) return;
                // R644 (user 11-14: "그 사람만 나가고, 나머지 파티원과 방은 그대로"): nor does a leader that vanished
                // (its PC died) take its party out of the waiting room they sit in. A leader that called the search
                // off first ("idle") still does.
                if (Match != 0 && Roster.ContainsKey(Self) && Route(Party) == Match.ToString())
                    Diagnose("파티장이 사라졌지만 대기실 자리는 그대로 둠");
                else { Cancel("파티장이 바뀌어 매칭 취소"); Error = Loc.T("파티장이 나갔습니다. 매칭이 취소되었습니다."); return; }
            }
            // Before the start the party moves as one. Once the match has started,
            // everyone plays it out on their own: a member who leaves, or whose
            // game dies, takes only its own seat with it (R60).
            if (IsLeader && Searching && !Started)
            {
                if (!queuedHumans.SequenceEqual(PartyMembers))
                {
                    // R644: a member gone from a party that already sits in a waiting room (its PC died, it left the
                    // party) gives up only its own seat: the rest stay, and the party asks for fewer seats from here on.
                    var still = PartyMembers;
                    if (Match != 0 && admitted && Roster.ContainsKey(Self) && still.Length > 0 && still.All(id => Array.IndexOf(queuedHumans, id) >= 0))
                    {
                        queuedHumans = still;
                        queuedMembers = queuedMembers.Where(id => BotIdentity.IsBot(id) || Array.IndexOf(still, id) >= 0).ToArray();
                        foreach (ulong id in cancelBaseline.Keys.Where(id => Array.IndexOf(still, id) < 0).ToList()) cancelBaseline.Remove(id);
                        Diagnose("파티원이 빠졌지만 대기실에 그대로 있음");
                    }
                    else { Cancel("파티 구성이 바뀌어 매칭 취소"); Error = Loc.T("파티 구성이 바뀌어 매칭을 취소했습니다."); return; }
                }
                foreach (var pair in cancelBaseline.ToList())
                {
                    string mark = SteamMatchmaking.GetLobbyMemberData(Id(Party), Id(pair.Key), "cancel");
                    if (pair.Value == mark) continue;
                    // R1011 (gap C): a member that could not get in is not one that cancelled.
                    bool failed = mark != null && mark.StartsWith(FailedMark, StringComparison.Ordinal);
                    // R1037 (gap M): and its party looks for another room by itself, a few times, before it stops. One
                    // that failed at a room the party has since left, and sits with the party again, changes nothing.
                    // R1197: sits, in Steam's room too. One whose join was never answered may have been let in all the same: it
                    // was on the roster, left the room as it gave up, and the party went into the match without it.
                    if (failed && Match != 0 && Roster.ContainsKey(pair.Key) && (!MatchFixes.MendHoles || Members(Match).Contains(pair.Key))) { cancelBaseline[pair.Key] = mark; continue; }
                    if (failed && SearchAgain($"파티원 {Name(pair.Key)} 님이 경기에 들어가지 못함", Loc.T("파티원이 들어오지 못해 다시 찾는 중...")))
                    { cancelBaseline[pair.Key] = mark; return; }
                    string why = failed ? $"파티원 {Name(pair.Key)} 님이 경기에 들어가지 못해 매칭 취소" : $"파티원 {Name(pair.Key)} 님이 취소해 매칭 취소";
                    string told = failed ? Loc.T("파티원이 경기에 들어가지 못해 매칭을 멈췄습니다.") : Loc.T("파티원이 취소했습니다.");
                    // R1150: asked of the room's host first, as the leader's own cancel is; the mark is dealt with.
                    if (AskToLeave(why, told)) { cancelBaseline[pair.Key] = mark; return; }
                    Cancel(why);
                    Status = told;
                    return;
                }
            }
            // R538: nor while this player goes back into the match it left - that is its own way, not the party's.
            if (IsLeader || Started || rejoining) return;
            // R1197: this PC pressed 매칭 시작 for its party and is out of the party's room since: Steam took it out of its rooms while
            // it hosted the match. Without a seat its matching ends here as 취소 would end it, with the way back into its match on
            // offer; it stood in the lobby "searching" until somebody pressed that.
            if (MatchFixes.MendHoles && Searching && (Match == 0 || !Roster.ContainsKey(Self)))
            { Fail(Loc.T("예약이 해제되었거나 파티원 연결이 끊겼습니다.")); return; }
            string route = Route(Party);
            if (route == "idle")
            {
                if (Match != 0) Diagnose("파티장이 매칭을 멈춰 방에서 나옴");
                if (Match != 0 || pending) { generation++; pending = false; DropJoin(); LeaveMatchInternal(withParty: true); }
                cancelledFollower = false; leftRoom = leftMatch = 0; followFailed = false; Status = Loc.T("파티 준비 완료. 파티장을 기다리는 중."); return;
            }
            // R644: a member that left the party's waiting room on its own goes with the party again once the party
            // moves on from that room (a new search, another room).
            // R1037 (gap M): so does one that could not get into the party's room - its leader searches again (SearchAgain).
            if (cancelledFollower && leftRoom != 0 && route != leftRoom.ToString())
            { cancelledFollower = false; leftRoom = 0; if (followFailed) { followFailed = false; Error = ""; } }
            if (cancelledFollower && leftMatch != 0 && route != leftMatch.ToString()) { cancelledFollower = false; leftMatch = 0; }
            if (cancelledFollower)
            {
                // Left the party's started match: back together when it ends.
                if (WaitingForParty) Status = leftRoom != 0 ? Loc.T("파티가 매칭 중입니다. 매칭이 끝나면 파티에 다시 합류합니다.")
                                                            : Loc.T("파티원들이 아직 경기 중입니다. 경기가 끝나면 파티로 다시 모입니다.");
                return;
            }
            if (route == "search")
            {
                if (pending) { generation++; pending = false; DropJoin(); }
                if (Match != 0) { Diagnose("파티장이 다른 방을 찾기 시작해 방에서 나옴"); LeaveMatchInternal(withParty: true); }
                Status = Loc.T("파티장이 매칭을 찾는 중..."); return;
            }
            // R1011: a member Steam has just turned away tries the same room again a moment later (FollowAgain).
            if (ulong.TryParse(route, out ulong target) && target != Match && !pending && Time.realtimeSinceStartup >= followRetryAt)
            { if (Match != 0) Diagnose($"파티장을 따라 방 {target}(으)로 옮김"); LeaveMatchInternal(withParty: true); Join(target, false); }
        }

        void PollMatch(float now)
        {
            // R1048: a room opened again after its match moves every PC on to its next round first.
            FollowRound();
            string phase = Data(Match, "phase");
            // Before the start the host is the best PC in the waiting room (R159,
            // ElectWaiting): the role and the reservations move to it through the
            // room's record ("host", "resv"), and a host who leaves hands the room
            // on. R644 (user 11-14): a waiting room no longer ends with its host either. A host
            // that leaves, dies or goes silent is followed by the next PC in line
            // (FollowWaitingHost), the way a running match's is (FollowHost); the room ends
            // only when its host closed it or nobody is left to take it.
            bool live = Started || phase == "playing";
            if (phase == "closed")
            {
                // Party-route and match-close notifications can arrive in either order
                // while the host merges an otherwise empty waiting room.
                if (invalidHostSince < 0) { invalidHostSince = now; Diagnose("대기실이 닫힘"); }
                if (now - invalidHostSince > 2) LeaveClosedRoom(live, now - invalidHostSince - 2);
                return;
            }
            if (!live && !FollowWaitingHost(Members(Match), now))
            {
                if (invalidHostSince < 0) { invalidHostSince = now; Diagnose("물리 담당 PC가 사라지고 이어받을 PC가 없어 대기실이 끝남"); }
                LeaveClosedRoom(false, now - invalidHostSince);
                return;
            }
            invalidHostSince = -1;
            // R644: without the owner that has gone silent, and (on a waiting room's host) the players it stopped hearing.
            if (!live) TrackLostPeers(now);
            else { ghost = 0; strandedSince = -1; }
            // R1037: who this PC's Steam lists in the waiting room, and when it last did (HoldAdoptedSeats).
            // R1052: in a running match as well (LineHeirs).
            bool newRoom = listedRoom != Match;
            if (newRoom) { listedRoom = Match; lastListed.Clear(); cameBack.Clear(); }
            foreach (ulong id in Members(Match))
            {
                if (!newRoom && Roster.ContainsKey(id) && !(lastListed.TryGetValue(id, out float seen) && seen == listedAt))
                    cameBack[id] = new KeyValuePair<float, string>(now, Data(Match, "grant_" + id));
                lastListed[id] = now;
            }
            listedAt = now;
            var present = PresentNow();
            FollowManager(present);
            NoteRoomChange();
            PublishFitness(now);
            if (live && !FollowHost(present, now)) return;
            // R1048: back on the room's screen before the room is open again - it waits there, and the room's host opens it.
            if (HeldOut) { WaitToReopen(); return; }
            // Players seated before this poll: only they hear about newcomers, not a
            // client that is just seeing the start (the last arrivals come with it).
            bool wasStarted = Started;
            // Only a seated player is in the match: one who came for an empty seat
            // stays in the lobby until the host seats it. A client promoted to host
            // must not fall into the waiting-room branch below: it has no
            // reservations and would end the match, so it is in the match too.
            if (live && (IsHost || Roster.ContainsKey(Self) || IsSpectator(Self))) Started = true;
            if (Started) PublishLoad();
            if (IsHost)
            {
                if (!Started)
                {
                    // R159: a host that has just taken the waiting room over writes nothing
                    // until the room is its own (only the owner can write it).
                    if (Owner(Match) == Self)
                    {
                        OpenDoor();   // (R1197, SteamSession.Answers.cs)
                        TellNear();   // (R1230, SteamSession.Distance.cs)
                        // R689: the seats as the last host left them stand a moment for those Steam does not list here yet.
                        if (adoptReservations) { LoadReservations(); adoptReservations = false; HoldAdoptedSeats(now); AdoptLeavers(now); present = PresentNow(); }
                        // R1138: this PC came for its party's seats and has the room itself before anyone answered it: it
                        // answers its own request as it would another party's, and then calls its party in.
                        if (AwaitsAnswer)
                        {
                            bool? seated = KickedIds(Match).Overlaps(queuedMembers) ? false :
                                           SeatParty(Self, new Request { kind = "reserve", ticket = ticket, party = PartyMark, members = queuedMembers });
                            if (seated == null && now < answerBy) return;
                            if (seated == false)
                            {
                                RetryAdmission(Loc.T("파티 전체가 들어갈 자리가 없습니다. 다시 찾는 중..."), Loc.T("이 방에는 파티 전체가 들어갈 자리가 없습니다."));
                                return;
                            }
                            admitted = seenRoster = true;
                            CallParty();
                            present = PresentNow();
                        }
                        foreach (var removed in reservations.Reconcile(present, now))
                        {
                            Diagnose(removed.Committed ? $"자리 정리: {Who(removed.Leader)} 님 파티가 모두 방을 나감"
                                                       : $"자리 예약 풀림: {Who(removed.Leader)} 님 파티 {removed.Members.Length}명(기한 안에 다 오지 못함)");
                            Set(Match, "grant_" + removed.Leader, removed.Ticket + "|expired");
                        }
                        // R695 (the user 2026-11-17: alone in a room it made, it moved to a spectator's seat and was thrown
                        // out with this message): a host in a spectator's seat has its place in the room too.
                        if (reservations.Find(Self) == null && !spectators.Contains(Self))
                        {
                            // R1037 (gap M): a party in random matching looks for another room by itself, a few times.
                            if (!SearchAgain("우리 파티가 기한 안에 다 들어오지 못함", Loc.T("파티원이 들어오지 못해 다시 찾는 중..."))) Fail(Loc.T("예약 시간 안에 파티가 모두 입장하지 못했습니다."));
                            return;
                        }
                        PublishRoster();
                        PublishListing(now);   // (R1223, SteamSession.Rooms.cs)
                        // R644: the room keeps the reservations and the order of succession current, so whoever
                        // takes a waiting room over from a host that died starts from them.
                        PublishReservations(false);
                        PublishWaitingSuccessors(present, now);
                        KeepManager(present);
                        KeepSpectators(present, now);
                        ForgetGrants(now);
                        TrackJoiners(present, now);
                        KeepLeavers();
                        SetChanged("seating", SeatingJoiners.ToString());
                        // R159: a start that is waiting for a newcomer's machine score goes on by itself.
                        // R693 / R962: or a room matchmaking made that is full for its size (nobody presses a start).
                        // R1197 (gap AC): a full room's start can wait a moment for a newcomer's machine score. Somebody gone in that
                        // moment, and the wish to start stood: five a side began as five against four. It is for a full room only.
                        bool full = !privateRoom && reservations.Ready;
                        if (MatchFixes.MendHoles && startFull && !full) { startWanted = false; startWaitSince = -1; }
                        startFull = full;
                        if (full || startWanted) StartNow();
                        if (!Started) ElectWaiting(present, now);
                    }
                    // R644: a host waiting for the room (handed to it, or taken over from a host that died while
                    // Steam still keeps that PC in the room) shows the room without the owner that has gone.
                    else { doorOf = 0; if (ghost != 0) Roster.Remove(ghost); }
                }
                else
                {
                    // A player who left leaves an empty seat on its team.
                    foreach (ulong id in Roster.Keys.ToArray())
                        if (!present.Contains(id) && !BotIdentity.IsBot(id)) Roster.Remove(id);
                    // R1052: what the scene link said of a player Steam no longer lists goes with it (one who comes back
                    // is weighed afresh once it is heard).
                    foreach (ulong id in livePeerSilence.Keys.Where(id => !present.Contains(id)).ToList()) livePeerSilence.Remove(id);
                    // Only the room's owner can write the seats (HOST.md). R504: the match's end first, if it came first.
                    if (Owner(Match) == Self) { WriteEnded(); PublishSeats(); KeepManager(present); Beat(now); PublishListing(now); }
                    // R697: a spectator that left the match is struck from the room's list.
                    if (Owner(Match) == Self)
                    {
                        var watchers = SpectatorIds(Match);
                        if (watchers.RemoveAll(id => !present.Contains(id)) > 0)
                            Set(Match, "spec", string.Join(",", watchers.Select(x => x.ToString(CultureInfo.InvariantCulture))));
                    }
                    AnnounceStartWhenDue(now);
                    PublishMembers();
                    PublishSuccessors(present, now);
                    CheckStruggle(present, now);
                    ElectLive(present, now);
                }
            }
            else
            {
                doorOf = 0;
                // R1138: only the room's owner can answer. One that has just got the room (the last one's PC had died) is given the
                // time to: the leader took the roster a moment before it was heard, and the next host gave up the seats of its party.
                if (AwaitsAnswer && Owner(Match) != answerOwner) { answerOwner = Owner(Match); answerBy = Math.Max(answerBy, now + AnswerWait / 2); }
                // R538: a player coming back asks for its own seat itself, whoever leads its party, and leaves the
                // party's route alone (its party did not come with it).
                if ((IsLeader || rejoining) && !admitted && !Leaving)
                {
                    string grant = Data(Match, "grant_" + Self);
                    if (grant == ticket + "|ok") { admitted = true; if (!rejoining) CallParty(); }
                    else if (rejoining && grant.StartsWith(ticket + "|", StringComparison.Ordinal))
                    {
                        // Refused: the match is decided, or it never was this player's. Nothing to come back to.
                        ForgetRejoin(); Fail(Loc.T(RejoinRefused));
                        return;
                    }
                    else if (grant.StartsWith(ticket + "|", StringComparison.Ordinal))
                    {
                        RetryAdmission(Loc.T("파티 전체가 들어갈 자리가 없습니다. 다시 찾는 중..."),
                                       grant == ticket + "|bots" ? Loc.T(BotsInPublicMessage) : Loc.T("이 방에는 파티 전체가 들어갈 자리가 없습니다."));
                        return;
                    }
                    else if (now >= nextRequest)
                    {
                        nextRequest = now + 2;
                        SendRequest(new Request { kind = "reserve", ticket = ticket, party = PartyMark, members = rejoining ? new[] { Self } : queuedMembers });
                    }
                }
                var before = wasStarted ? new HashSet<ulong>(Roster.Keys) : null;
                ReadRoster();
                // R644: the owner that has gone silent is no longer shown (its seat is given up once the room can be written).
                if (!live && ghost != 0) Roster.Remove(ghost);
                if (before != null) NoteArrivals(Roster.Keys.Where(id => !before.Contains(id)));
                // R694: a spectator's seat is a seat too.
                bool watching = IsSpectator(Self);
                if (Roster.ContainsKey(Self) || watching)
                {
                    // R689 (the 11-15 build test, the fourth match): a player coming back is seated once the host has
                    // answered its own request (the grant above), not because the room's roster has it. A host that leaves
                    // a match leaves its last roster in the room, itself on it: coming back into that room at once, a PC
                    // found itself there, stopped asking for its seat, and the next host's first roster - without it, as
                    // it had been away - threw it out ("예약이 해제되었거나 파티원 연결이 끊겼습니다"). Now it goes on
                    // asking until the host, the room's owner by then, seats it.
                    // R1138 (gap P of the 12-22 matchmaking load simulation, SESSION §18): so is a party's leader that comes into
                    // a waiting room. One that called its matching off and searched again at once came back into the same
                    // room, whose roster still had it (what the room's last host wrote on its way out was lost); it took that
                    // for its seat and called its party in, the next host gave up the old seats of those not back yet, and
                    // the leader went into the match without them. After AnswerWait without an answer (a room nobody can
                    // write) the roster counts as before.
                    bool waits = rejoining ? !admitted : AwaitsAnswer && !live && now < answerBy;
                    if (!waits) { admitted = true; seenRoster = true; }
                    // Steam can deliver roster and grant metadata in either order.
                    if (!waits && IsLeader && !rejoining && Route(Party) != Match.ToString()) CallParty();
                }
                // R1183: a match that twice did not answer is no match to come back to. Its owner could keep it looking alive
                // ("beat") and never answer: the way back stayed on offer, and with it no new match could be looked for.
                if (!seenRoster && now > deadline && rejoining && ++rejoinUnanswered >= 2) ForgetRejoin();
                if (!seenRoster && now > deadline) { RetryAdmission(Loc.T("입장 승인이 시간 초과되었습니다.")); return; }
                if (seenRoster && !Roster.ContainsKey(Self) && !watching)
                {
                    // R1037 (gap M): a party in random matching looks for another room by itself, a few times.
                    if (!SearchAgain("자리 예약이 풀림", Loc.T("매칭을 다시 찾는 중..."))) Fail(Loc.T("예약이 해제되었거나 파티원 연결이 끊겼습니다."));
                    return;
                }
                // R697: a spectator goes into the match with the room, to watch.
                Started = phase == "playing" && (Roster.ContainsKey(Self) || watching);
            }
            SendAsk(now);
            int away = Away;
            Status = Leaving ? Loc.T(LeavingMessage)
                   : NoteShowing ? Note
                   : Started ? (away > 0 ? Loc.F("경기 중입니다. 자리를 비운 {0}명은 경기가 끝나기 전에 돌아올 수 있습니다.", away) : Loc.T("경기 시작! WASD 이동, Space 점프."))
                   : live ? Loc.T("나갔던 경기로 돌아가는 중...")
                   : RoomHeld ? Loc.T(RoomHeldMessage)
                   : startWanted ? Loc.T("경기 시작 준비 중...")
                   // R1037 (gap N): of the room's own seats - Sword Fight's four a side seat 8, Pawn Rush three a side 6;
                   // it used to read "/12명" whatever the size.
                   : Loc.F("매칭 중 ({1}명 중 {0}명)", Roster.Count, 2 * RoomSize);
        }

        // A room whose host has gone without handing it on, or that its host closed. R503 [8]: it is a waiting
        // room (a host alone in it searched for an older room or cancelled before another party had its seats, or
        // it crashed), so a party searching in public matchmaking looks for another room instead of leaving the
        // queue: the leader goes on searching, and its members wait for the leader's next room rather than call
        // the party's search off (a member's own Cancel writes "cancel", which stops its leader's search too).
        void LeaveClosedRoom(bool live, float overdue)
        {
            string ended = Loc.T("방이 닫혔습니다. 파티로 돌아갑니다.");
            if (!live && IsLeader && Searching) { RetryAdmission(Loc.T("매칭을 다시 찾는 중..."), ended); return; }
            if (!live && !IsLeader && Party != 0 && Route(Party) == Match.ToString() && overdue < ClosedRoomWait)
            { Status = Loc.T("파티장이 매칭을 다시 찾는 중..."); return; }
            Fail(ended);
        }

        // ---- Host election and migration (Docs/Network/HOST.md) ----

        // Our fitness and ping location, as member data of the match room, so the
        // host can rank everyone. Republished only on a real change.
        void PublishFitness(float now)
        {
            int current = CurrentFitness;
            if (current > 0 && now >= nextFitPublish &&
                (publishedFit <= 0 || Math.Abs(current - publishedFit) > publishedFit * .15))
            {
                SteamMatchmaking.SetLobbyMemberData(Id(Match), "fit", current.ToString());
                publishedFit = current; nextFitPublish = now + 2;
            }
            int machine = RoomFitness;
            if (machine > 0 && machine != publishedBase)
            {
                SteamMatchmaking.SetLobbyMemberData(Id(Match), "base", machine.ToString());
                publishedBase = machine;
            }
            if (publishedLoc == "")
            {
                string location = LocalPingLocation();
                if (location != "") { SteamMatchmaking.SetLobbyMemberData(Id(Match), "loc", location); publishedLoc = location; }
            }
        }

        // Our loading progress as member data "load", written only when it moved
        // enough to matter (MatchStart.WorthPublishing).
        void PublishLoad()
        {
            if (!MatchStart.WorthPublishing(loadPercent, publishedLoad)) return;
            SteamMatchmaking.SetLobbyMemberData(Id(Match), "load", MatchStart.Format(loadPercent));
            publishedLoad = loadPercent;
        }

        // Keeps Host on the newest host record once the match is live, replaces
        // a host that is gone or silent, and moves the lobby's ownership to the
        // host. False when the match had to end.
        bool FollowHost(HashSet<ulong> present, float now)
        {
            if (hostSince < 0) hostSince = now;
            // 1. The room's record ("host", "epoch", written by the owner), then the
            //    claims of the hosts that took over after it, one after another
            //    (HostElection.Follow). A claim counts only from the next host in
            //    line and only one epoch above what this PC can see (R295: any
            //    member's claim of any size used to be followed). Every PC reads the
            //    same room, so two successors that both stepped in settle on the one
            //    in line, and a PC that stepped in on a passing view of the room
            //    (a player it took for gone was not) steps back down.
            //    R1052: a claim may pass over several in line at once, as in the waiting room (HostElection.FollowLine).
            ulong recordHost = ParseId(Data(Match, "host"));
            int recordEpoch = ParseInt(Data(Match, "epoch"));
            var heirs = Heirs(present);
            var claims = heirs.ToDictionary(c => c.Id, c => c.Id == Self ? ownClaim : ParseInt(MemberData(Match, c.Id, "claim")));
            // R504: and whom each one passed over when it claimed (PassOver). R1052: everyone before it in line it passed.
            var passed = heirs.ToDictionary(c => c.Id, c => (ICollection<ulong>)HostElection.Decode(c.Id == Self ? ownPast : MemberData(Match, c.Id, "past")));
            ulong newest = HostElection.FollowLine(recordHost, recordEpoch, Math.Max(recordEpoch, epoch), PublishedSuccessors(), claims, heirs, out int newestEpoch, passed);
            bool here = newest != 0 && (newest == Self || present.Contains(newest));
            if (here && (newestEpoch > epoch || (newest != Host && (newestEpoch == epoch || Host == Self))))
                ChangeHost(newest, newestEpoch, newest == Self ? Loc.T("이 PC가 물리 계산을 맡았습니다.") : Loc.F("물리 담당 PC가 {0} 님으로 바뀌었습니다.", Name(newest)));

            // 2. A host gone from the room, or silent past the grace period, is
            //    replaced by its successor. Only the successor acts; everyone else
            //    follows its claim through step 1 on a later poll. A player still
            //    waiting for an empty seat is not in the match yet and stays out.
            //    R503 [5]: a silent host only once someone else does not hear it either (SilenceShared).
            //    R1052: the waiting room's ordered line (FollowWaitingHost). This PC's place in it (LineHeirs: a player its
            //    Steam stopped listing a moment ago keeps its place): the first steps in at once, each one after it waits
            //    PassOverAfter for every place before it and then passes over everyone before it. A seated player is
            //    always in line, so a match with a live player in it no longer ends for want of a successor. A host the
            //    match was handed to that never answers counts as silent (NeverAnswered).
            //    And a newer host on the room's record that this PC's Steam stopped listing a moment ago (Kept): the
            //    others follow it, and the order on the room is its own by now (it publishes who comes after it), in
            //    which this PC, its list lagging, would find itself first. It waits for its list instead.
            bool seated = !IsHost && Roster.ContainsKey(Self);
            PublishQuiet(seated && hostSilence >= QuietAfter ? epoch : 0);
            if (seated)
            {
                bool left = !present.Contains(Host);
                bool silent = hostSilence >= MigrateAfterSilence && now - hostSince >= MigrationGrace;
                bool recordAhead = recordEpoch > epoch && recordHost != 0 && recordHost != Host && recordHost != Self &&
                                   !present.Contains(recordHost) && Kept(recordHost, now);
                if (!recordAhead && (left || silent || NeverAnswered(now)))
                {
                    var inLine = LineHeirs(present, now);
                    var line = HostElection.Line(PublishedSuccessors(), inLine.Select(c => c.Id).ToList(), Host, inLine);
                    int place = line.IndexOf(Self);
                    if (place < 0)
                    {
                        Fail(SteamEdition.TellsHost ? Loc.T("물리 계산을 맡은 PC가 사라지고 이어받을 PC가 없어 경기가 끝났습니다. 파티로 돌아갑니다.")
                                                    : Loc.T("경기를 이어 갈 수 없어 끝났습니다. 파티로 돌아갑니다."));
                        return false;
                    }
                    if (left || SilenceShared(present))
                    {
                        if (place == 0) Promote(left);
                        else
                        {
                            // Counted from when this PC came to this place: one before it whose kept place runs out moves
                            // everyone behind it up at once, and the next one in line then steps in - the one after it
                            // must not act on the time it waited further back.
                            if (passOverSince < 0 || place < passOverPlace) passOverSince = now;
                            passOverPlace = place;
                            if (now - passOverSince >= PassOverAfter * place) PassOver(line.Take(place).ToList());
                        }
                    }
                    else passOverSince = -1;
                }
                else passOverSince = -1;
            }

            // 3. Only the owner can write the room's data, and Steam hands a
            //    departed owner's lobby to anyone, so ownership follows the host.
            //    R644: once the host has answered - its "claim" is the number this PC follows, written when it
            //    took the role (ChangeHost) - or after OwnerFallback. Steam sends room data a moment after it is
            //    written and a change of owner at once: a host that wrote the new record and moved the room in the
            //    same breath could lose the record (only the owner's writes count), and the room then went back and
            //    forth between the two PCs. A host that answers has read the record, so it has reached Steam.
            //    R1052: never to one the match was handed to that never answered (NeverAnswered): only the owner writes the
            //    room, and a PC that is gone would keep it.
            if (Host != Self && Owner(Match) == Self && present.Contains(Host) && now >= nextOwnerFix &&
                (ParseInt(MemberData(Match, Host, "claim")) == epoch || (now - hostSince >= (MatchFixes.MendHoles ? StartFallback : OwnerFallback) && !NeverAnswered(now))))
            { nextOwnerFix = now + 1; SteamMatchmaking.SetLobbyOwner(Id(Match), Id(Host)); }
            // 4. A host that owns the room keeps its record current.
            if (IsHost && Owner(Match) == Self && (recordHost != Self || recordEpoch != epoch))
            { Set(Match, "host", Self.ToString()); Set(Match, "epoch", epoch.ToString()); }
            return true;
        }

        // R503 [5]: member data "quiet" says which host this PC has not heard from for QuietAfter: that host's epoch,
        // empty while it hears it. Written on change only.
        void PublishQuiet(int silentEpoch)
        {
            string value = silentEpoch > 0 ? silentEpoch.ToString() : "";
            if (value == publishedQuiet) return;
            SteamMatchmaking.SetLobbyMemberData(Id(Match), "quiet", value);
            publishedQuiet = value;
        }

        // R503 [5]: a successor whose own connection dropped for a few seconds looked just like a silent host. It
        // stepped in, and once its connection was back its claim reached the room and everyone followed it, the
        // healthy host too, back to the stale match it had run alone (HOST.md §8: one bad link must not move the
        // host). Now the silence counts once another seated player who has loaded and hears the same host does
        // not hear it either. An outage freezes this PC's view of the room, so those players still look as if they
        // hear the host. With nobody to ask (two players, the rest bots or still loading), this PC's view decides.
        bool SilenceShared(HashSet<ulong> present)
        {
            bool asked = false;
            string mark = epoch.ToString();
            foreach (ulong id in present)
            {
                if (id == Self || id == Host || BotIdentity.IsBot(id) || !Roster.ContainsKey(id) || LoadPercent(id) < MatchStart.Ready) continue;
                if (MemberData(Match, id, "quiet") == mark) return true;
                asked = true;
            }
            return !asked;
        }

        // The successor steps in: one epoch above the newest it knows (step 1 has
        // already followed every claim that counts), announced as a claim until it
        // owns the room and can write the record itself. Claims that do not count
        // are not outbid (R295: a forged int.MaxValue made this one wrap round).
        // R1052: `left` - the host is out of the room (not silent in it), which the line says, as the waiting room's does.
        void Promote(bool left)
        {
            // R504: a word left from an earlier pass-over would make this claim one too.
            if (ownPast != "") { ownPast = ""; SteamMatchmaking.SetLobbyMemberData(Id(Match), "past", ""); }
            ownClaim = HostElection.NextEpoch(Math.Max(epoch, ParseInt(Data(Match, "epoch"))));
            SteamMatchmaking.SetLobbyMemberData(Id(Match), "claim", ownClaim.ToString());
            ChangeHost(Self, ownClaim, left ? Loc.T("물리 담당 PC가 방을 나가 이 PC가 물리 계산을 이어받았습니다.")
                                            : Loc.T("물리 담당 PC의 연결이 끊겨 이 PC가 물리 계산을 이어받았습니다."));
            if (Owner(Match) == Self) { Set(Match, "host", Self.ToString()); Set(Match, "epoch", ownClaim.ToString()); }
        }

        // R504: a host gone or silent whose next in line never stepped in (frozen, still loading, or behind the same dead
        // router as the host) used to end the match. The one after it in line waits its turn, then steps in. A silent
        // host counts as for Promote (SilenceShared), so this PC's own outage still moves nothing; those passed over stay
        // witnesses, so with nobody else seated a frozen next in line still blocks a silent host's replacement.
        // R1052: it names everyone before it in line it passes over ("past", which is what makes its claim count:
        // HostElection.FollowLine) and claims as many epochs up as it passes, plus one: if one passed over claims after
        // all, it is followed first and this PC after it.
        void PassOver(List<ulong> over)
        {
            ownPast = HostElection.Encode(over);
            SteamMatchmaking.SetLobbyMemberData(Id(Match), "past", ownPast);
            int number = Math.Max(epoch, ParseInt(Data(Match, "epoch")));
            for (int i = 0; i <= over.Count; i++) number = HostElection.NextEpoch(number);
            ownClaim = number;
            SteamMatchmaking.SetLobbyMemberData(Id(Match), "claim", ownClaim.ToString());
            ChangeHost(Self, ownClaim, Loc.F("물리 담당 PC도 다음 차례({0})도 응답하지 않아 이 PC가 물리 계산을 이어받았습니다.", string.Join(", ", over.Select(Name))));
            if (Owner(Match) == Self) { Set(Match, "host", Self.ToString()); Set(Match, "epoch", ownClaim.ToString()); }
        }

        // The current host gives the role away: at the start, when it is too
        // slow, or when it leaves a live match.
        void HandOff(ulong next, IEnumerable<ulong> ranked, string note, bool notify = true)
        {
            int nextEpoch = HostElection.NextEpoch(epoch);
            Set(Match, "host", next.ToString()); Set(Match, "epoch", nextEpoch.ToString());
            Set(Match, "successors", HostElection.Encode(ranked.Where(id => id != next)));
            // R644: the room itself moves once the new host has answered (FollowHost step 3), not here.
            ChangeHost(next, nextEpoch, note, notify);
        }

        void ChangeHost(ulong next, int newEpoch, string note, bool notify = true)
        {
            ulong previous = Host;
            Host = next; epoch = newEpoch; hostSilence = 0; orphanSince = -1; passOverSince = -1;
            float now = Time.realtimeSinceStartup;
            hostSince = now;
            // R1197 (gap Y): the waiting room's host that is the match's first as well holds its number too, and says so.
            if (MatchFixes.MendHoles && previous == next && next == Self && Match != 0 && ownClaim != newEpoch)
            { ownClaim = newEpoch; SteamMatchmaking.SetLobbyMemberData(Id(Match), "claim", ownClaim.ToString()); }
            if (previous == next) return;
            Diagnose($"물리 담당 바뀜: {Who(previous)} → {Who(next)}" + (string.IsNullOrEmpty(note) || !SteamEdition.NamesInLog ? "" : $" ({note})"));
            // R1052: what the last host's scene link heard is not this one's (it starts its count when it hears a player).
            livePeerSilence.Clear();
            // R525: a PC that becomes the host starts from the room's roster, the one the host before it wrote last.
            // Its own copy was its last read as a player, a poll or more old: at the start (StartGame moves the role to
            // the best PC in the same poll that seats the last arrival) the new host published that copy and threw out
            // whoever had sat down since ("예약이 해제되었거나 파티원 연결이 끊겼습니다", found in a six-player simulation).
            if (next == Self && Match != 0) ReadRoster();
            // R644: and it says which host number it holds, which is what moves the room to it (FollowHost step 3).
            if (next == Self && Match != 0 && ownClaim != newEpoch)
            { ownClaim = newEpoch; SteamMatchmaking.SetLobbyMemberData(Id(Match), "claim", ownClaim.ToString()); }
            // R683 (the 11-15 build test): a PC that saw the match's result while another PC hosted it (SawResult, on
            // every PC) takes the end with the role. Only the host writes "ended", once the room is its own (R504),
            // and a host that left with the end unwritten took it along: the next host had seen the result, but as a
            // player it had nothing to write, and the room stayed "playing" for everyone who had left it.
            if (next == Self && Match != 0 && resultSeen == Match) endWanted = true;
            lastHandoff = now;
            // R536: whoever hosts now weighs the room afresh from the players it finds (ElectLive).
            liveElectorate = null; liveSeen = "";
            // R1226 (44): the submission says nothing of it, and leaves the line that shows (a new manager's) as it is.
            if (TellsHost) { Note = hostNote = note; noteUntil = now + 6; }
            // The next host sets the room's door afresh.
            joinable = -1;
            if (notify) HostChanged?.Invoke(previous, next);
        }

        // ---- The waiting room's host (R159, 승규: "입장씬부터 PC 성능 1등이 방장") ----

        // The waiting room's host hands the room to the best PC in it: machine
        // scores (HostElection.StartHost), each player seated and measured. A score
        // only rises (each PC's best sitting so far, R294), so the order settles and does not flicker.
        // R644: the first move in a room goes to the best PC by any lead; a move after it needs
        // HostElection.WaitingMargin (the room's host number tells every host whether there was one).
        void ElectWaiting(HashSet<ulong> present, float now)
        {
            if (now < nextWaitElect || now - lastHandoff < WaitingHandoffCooldown || startWanted || HoldingLeavers) return;
            // R1138: nor with a spectator still on its way in (SeatApart): since when its seat waits only this PC knows
            // (spectatorSince), and the next host gave the seat up at once (KeepSpectators).
            if (spectators.Any(spectatorSince.ContainsKey)) return;
            nextWaitElect = now + 1;
            // R1048: nor to a PC still on the last match's result (it is not running the room's stream yet).
            var candidates = Candidates(present).Where(c => c.Id == Self || (Seated(c.Id, present) && InRoomNow(c.Id) && !(c.Id == unanswered && now - unansweredAt < UnansweredFor))).ToList();
            ulong next = HostElection.StartHost(Self, candidates, WaitingMoveMargin);
            bool move = next != Self && !HostElection.Unknown(Pick(candidates, next));
            // R294: what the election compared, whenever that changes (a player in or out, a new
            // score), so Player.log on the host says why the role stayed or moved.
            string seen = string.Join(" · ", candidates.Select(c =>
                $"{LogName(c.Id)}{(c.Id == Self ? "(지금 담당)" : "")} 성능 {(c.BaseFitness > 0 ? c.BaseFitness.ToString() : "측정 전")} 핑 {c.PingMs}"));
            if (seen != lastWaitElection)
            {
                lastWaitElection = seen;
                Debug.Log($"[ChessFight] 물리 담당 정하기(대기실): {seen} → " + (move ? $"{LogName(next)} 님에게 넘김" : "그대로") +
                          (wepoch > 1 ? $" (이미 한 번 넘긴 방: {(HostElection.WaitingMargin - 1) * 100:0}% 이상 좋을 때만)" : ""));
            }
            if (move) HandOffWaiting(next, Loc.F("PC 성능 1등인 {0} 님의 PC가 물리 계산을 맡습니다.", Name(next)));
        }
        // R644: how much better another PC must be for the waiting room (and its start) to move the host role.
        double WaitingMoveMargin => wepoch > 1 ? HostElection.WaitingMargin : HostElection.StartMargin;

        // R525: who stands in the waiting room without a seat yet, and since when (SeatingJoiners holds the start).
        void TrackJoiners(HashSet<ulong> present, float now)
        {
            var seated = new HashSet<ulong>(reservations.Groups.SelectMany(g => g.Members));
            foreach (ulong id in spectators) seated.Add(id);
            foreach (ulong id in unseatedSince.Keys.ToList())
                if (!present.Contains(id) || seated.Contains(id)) unseatedSince.Remove(id);
            foreach (ulong id in present)
                if (id != Self && !seated.Contains(id) && !BotIdentity.IsBot(id) && !unseatedSince.ContainsKey(id)) unseatedSince[id] = now;
        }

        // A player whose whole party has arrived: only they may host the waiting room
        // (a party still on its way can be released, and its members with it).
        bool Seated(ulong id, HashSet<ulong> present)
        {
            var g = reservations.Find(id);
            // R695: a spectator is in the room for good as well (a room left to its spectators goes on under one of them).
            return (g != null && g.Committed || spectators.Contains(id)) && present.Contains(id) && !BotIdentity.IsBot(id);
        }

        // The record: the reservations, then who hosts, under the next host number, and who follows after.
        // R644: the room itself moves later, once the new host has answered (FollowWaitingHost, 4). Steam sends
        // room data a moment after it is written but a change of owner at once, so a record written in the same
        // breath as SetLobbyOwner could arrive after the room had moved and be dropped (only the owner's writes
        // count): the room then stood under its new owner with the old host on record, went back, and was handed
        // over again every few seconds (user 11-14: "깜빡이면서 물리 담당이 완전히 이전되지 않음").
        // `leaving`: this host is on its way out of the room and is not in line after `next`.
        void HandOffWaiting(ulong next, string note, bool notify = true, bool leaving = false)
        {
            var present = PresentNow();
            PublishReservations(true);
            int number = HostElection.NextEpoch(wepoch);
            Set(Match, "host", next.ToString()); Set(Match, "wepoch", number.ToString());
            Set(Match, "successors", HostElection.Encode(HostElection.RankAlone(
                Candidates(present).Where(c => c.Id != next && (!leaving || c.Id != Self) && (c.Id == Self || Seated(c.Id, present))))));
            reservations.Clear();
            startWanted = startFull = false; startWaitSince = -1;
            admitted = seenRoster = true;
            ChangeWaitingHost(next, number, note, notify);
            waitingHandedTo = next; handedAt = Time.realtimeSinceStartup;
        }

        // R644: the waiting room's host as every PC follows it. Before, everyone followed the room's record
        // alone and took a host that had gone - left without its record arriving, crashed, lost power - for the
        // end of the room: 2 seconds later everyone in it was sent off to find another (user 11-14: "물리담당PC가
        // 나갔을 경우 방이 터져서 각각의 참가자들이 새로운 방으로 전이됨"). Now it moves like a running match's
        // (FollowHost), with its own numbers: the room's record ("host" under "wepoch") and after it the claims
        // ("wclaim") of the next PCs in line (the room's "successors": machine scores, best first). A host gone
        // from the room is followed at once by the next in line; one that is still in Steam's room but silent on
        // the lobby's stream for WaitingSilence, once another seated player does not hear it either ("wquiet").
        // False when the room has to end: its host is gone and nobody is left, or stepped in, to take it.
        bool FollowWaitingHost(HashSet<ulong> present, float now)
        {
            if (hostSince < 0) hostSince = now;
            // 1. The record, then the claims of the hosts after it, one after another.
            ulong recordHost = ParseId(Data(Match, "host"));
            int recordEpoch = Math.Max(1, ParseInt(Data(Match, "wepoch")));
            var heirs = WaitingHeirs(present);
            var claims = heirs.ToDictionary(c => c.Id, c => c.Id == Self ? ownWClaim : ParseInt(MemberData(Match, c.Id, "wclaim")));
            // And whom each one passed over when it claimed (WaitingPassOver).
            var passed = heirs.ToDictionary(c => c.Id, c => (ICollection<ulong>)HostElection.Decode(c.Id == Self ? ownWPast : MemberData(Match, c.Id, "wpast")));
            ulong newest = HostElection.FollowLine(recordHost, recordEpoch, Math.Max(recordEpoch, wepoch), PublishedSuccessors(), claims, heirs, out int newestEpoch, passed);
            bool here = newest != 0 && (newest == Self || present.Contains(newest));
            if (here && (newestEpoch > wepoch || (newest != Host && (newestEpoch == wepoch || Host == Self))))
            {
                bool byRecord = newest == recordHost && newestEpoch == recordEpoch;
                ChangeWaitingHost(newest, newestEpoch,
                    !byRecord ? (newest == Self ? Loc.T("이 PC가 물리 계산을 맡았습니다.") : Loc.F("물리 담당 PC가 {0} 님으로 바뀌었습니다.", Name(newest)))
                    : newest == Self ? Loc.T("PC 성능 1등이라 이 PC가 물리 계산을 맡았습니다.") : Loc.F("PC 성능 1등인 {0} 님의 PC가 물리 계산을 맡았습니다.", Name(newest)));
            }

            // 2. A host gone from the room, or silent, is replaced by the next in line. Only that PC acts; everyone
            //    else follows its claim through step 1.
            bool seated = !IsHost && Roster.ContainsKey(Self);
            bool gone = !IsHost && (Host == 0 || !present.Contains(Host));
            PublishWaitingQuiet(seated && !gone && hostSilence >= WaitingQuietAfter ? wepoch : 0);
            if (seated)
            {
                // R1048: a PC still on the last match's result steps in for a host that has gone, not for one it cannot hear.
                bool silent = !gone && hostSilence >= WaitingSilence && now - hostSince >= WaitingSilence && InRoomNow(Self);
                if (gone || silent)
                {
                    // This PC's place in line. The first steps in at once. Each one after it waits its turn - PassOverAfter
                    // for every place before it - and then passes over everyone before it: they did not step in (their PCs
                    // are dead too, though Steam still lists them). A seated player is always in line, so a waiting room
                    // with a live player in it does not end.
                    var heirsNow = WaitingHeirs(present);
                    var line = HostElection.Line(PublishedSuccessors(), heirsNow.Select(c => c.Id).ToList(), Host, heirsNow);
                    int place = line.IndexOf(Self);
                    if (place < 0) return false;
                    if (gone || WaitingSilenceShared(present))
                    {
                        if (place == 0) PromoteWaiting(gone);
                        else
                        {
                            if (passOverSince < 0) passOverSince = now;
                            if (now - passOverSince >= PassOverAfter * place) WaitingPassOver(line.Take(place).ToList());
                        }
                    }
                    else passOverSince = -1;
                }
                else passOverSince = -1;
            }
            else if (gone)
            {
                // In the room without a seat yet: a room whose host is gone and that nobody takes over is no room to wait in.
                if (orphanSince < 0) orphanSince = now;
                else if (now - orphanSince > UnseatedOrphan) return false;
                ShutOrphanedRoom(present, now);   // (R1197, SteamSession.Answers.cs)
            }
            else { orphanSince = -1; heirlessSince = -1; }

            // 3. A handover the new host never answered (its game froze as the role came): the old host, still the
            //    room's owner, takes the role back. (One that left instead is replaced in step 2, by whoever is next.)
            if (waitingHandedTo != 0 && (Host != waitingHandedTo || Owner(Match) != Self)) waitingHandedTo = 0;
            if (waitingHandedTo != 0 && ParseInt(MemberData(Match, Host, "wclaim")) != wepoch && now - handedAt > WaitingHandoffGrace)
            {
                ulong silentOne = Host;
                waitingHandedTo = 0;
                unanswered = silentOne; unansweredAt = now;
                ownWClaim = HostElection.NextEpoch(wepoch);
                SteamMatchmaking.SetLobbyMemberData(Id(Match), "wclaim", ownWClaim.ToString());
                ChangeWaitingHost(Self, ownWClaim, Loc.F("{0} 님의 PC가 물리 계산을 받지 않아 이 PC가 다시 맡았습니다.", Name(silentOne)));
            }

            // 4. Only the owner can write the room, and Steam hands a departed owner's room to anyone, so the room
            //    follows the host - once the host has answered with the number this PC follows (see HandOffWaiting).
            if (Host != Self && Owner(Match) == Self && present.Contains(Host) && now >= nextOwnerFix &&
                ParseInt(MemberData(Match, Host, "wclaim")) == wepoch)
            { nextOwnerFix = now + 1; SteamMatchmaking.SetLobbyOwner(Id(Match), Id(Host)); }
            // 5. Whoever owns the room keeps its record on the host it follows: the host itself, or an owner that
            //    follows a claim (it then passes the room on, 4).
            if (Owner(Match) == Self && Host != 0 && (IsHost || present.Contains(Host)) && (recordHost != Host || recordEpoch != wepoch))
            { Set(Match, "host", Host.ToString()); Set(Match, "wepoch", wepoch.ToString()); }

            // 6. The PC on the room's record still owns the room while everyone follows a claim past it, and it
            //    neither writes the record (5) nor passes the room on (4): it is gone though Steam still lists it
            //    (it lost power). A live owner does both within a poll and never looks so for GhostAfter.
            ulong owner = Owner(Match);
            // (For RoomHeld: since when the room has not been its host's own.)
            if (owner == Host || Host == 0) ownerAwaySince = -1;
            else if (ownerAwaySince < 0) ownerAwaySince = now;
            bool stranded = owner != 0 && owner != Self && owner != Host && owner == recordHost && Host != 0 && present.Contains(owner) && recordEpoch < wepoch;
            if (!stranded) { strandedSince = -1; if (ghost != 0) { Diagnose($"끊겼던 방 주인이 정리됨: {Who(ghost)}"); ghost = 0; } }
            else
            {
                if (strandedSince < 0) strandedSince = now;
                if (ghost != owner && now - strandedSince >= GhostAfter)
                {
                    ghost = owner;
                    Diagnose($"방 주인 {Who(owner)} 님의 PC가 응답하지 않음: Steam이 정리할 때까지 명단에서 뺌");
                }
            }
            return true;
        }

        // The seated players here, as the waiting room's fallback order knows them: by the machine scores they published.
        List<HostElection.Candidate> WaitingHeirs(HashSet<ulong> present) =>
            present.Where(id => !BotIdentity.IsBot(id) && Roster.ContainsKey(id)).Select(id => new HostElection.Candidate
            { Id = id, Fitness = id == Self ? publishedBase : ParseScore(MemberData(Match, id, "base")), PingMs = -1 }).ToList();

        // The next in line steps in: one number above the newest it knows, announced as its claim until the
        // room is its own and it can write the record. The reservations come from the room ("resv") then.
        void PromoteWaiting(bool gone)
        {
            // A word left from an earlier pass-over would make this claim one too.
            if (ownWPast != "") { ownWPast = ""; SteamMatchmaking.SetLobbyMemberData(Id(Match), "wpast", ""); }
            ownWClaim = HostElection.NextEpoch(Math.Max(wepoch, ParseInt(Data(Match, "wepoch"))));
            SteamMatchmaking.SetLobbyMemberData(Id(Match), "wclaim", ownWClaim.ToString());
            ChangeWaitingHost(Self, ownWClaim, gone ? Loc.T("물리 담당 PC가 방을 나가 이 PC가 물리 계산을 이어받았습니다.")
                                                    : Loc.T("물리 담당 PC의 연결이 끊겨 이 PC가 물리 계산을 이어받았습니다."));
            if (Owner(Match) == Self) { Set(Match, "host", Self.ToString()); Set(Match, "wepoch", wepoch.ToString()); }
        }

        // The ones before this PC in line did not step in: it says whom it passes over ("wpast", which is what makes
        // its claim count: HostElection.FollowLine) and claims as many numbers up as it passes, plus one.
        void WaitingPassOver(List<ulong> over)
        {
            ownWPast = HostElection.Encode(over);
            SteamMatchmaking.SetLobbyMemberData(Id(Match), "wpast", ownWPast);
            int number = Math.Max(wepoch, ParseInt(Data(Match, "wepoch")));
            for (int i = 0; i <= over.Count; i++) number = HostElection.NextEpoch(number);
            ownWClaim = number;
            SteamMatchmaking.SetLobbyMemberData(Id(Match), "wclaim", ownWClaim.ToString());
            ChangeWaitingHost(Self, ownWClaim, Loc.F("물리 담당 PC도 다음 차례({0})도 응답하지 않아 이 PC가 물리 계산을 이어받았습니다.", string.Join(", ", over.Select(Name))));
            if (Owner(Match) == Self) { Set(Match, "host", Self.ToString()); Set(Match, "wepoch", wepoch.ToString()); }
        }

        // As SilenceShared, in a waiting room: this PC's own link dropping must not move the host role, so its
        // silence counts once another seated player does not hear the host either. With nobody to ask it decides.
        bool WaitingSilenceShared(HashSet<ulong> present)
        {
            bool asked = false;
            string mark = wepoch.ToString();
            foreach (ulong id in present)
            {
                if (id == Self || id == Host || BotIdentity.IsBot(id) || !Roster.ContainsKey(id)) continue;
                if (MemberData(Match, id, "wquiet") == mark) return true;
                asked = true;
            }
            return !asked;
        }

        // Member data "wquiet": the waiting room's host number this PC has not heard for WaitingQuietAfter, empty while it hears it.
        void PublishWaitingQuiet(int silentEpoch)
        {
            string value = silentEpoch > 0 ? silentEpoch.ToString() : "";
            if (value == publishedWQuiet) return;
            SteamMatchmaking.SetLobbyMemberData(Id(Match), "wquiet", value);
            publishedWQuiet = value;
        }

        // The waiting room's host is `next` under host number `number`. A PC that takes the role reads the room's
        // seats and, once the room is its own, its reservations; it says which number it holds ("wclaim"), which
        // is what moves the room to it. One that gives the role away keeps no books.
        void ChangeWaitingHost(ulong next, int number, string note, bool notify = true)
        {
            ulong previous = Host;
            Host = next; wepoch = number; hostSilence = 0; orphanSince = -1; passOverSince = -1;
            float now = Time.realtimeSinceStartup;
            hostSince = now;
            if (previous == next) return;
            Diagnose($"물리 담당 바뀜(대기실 {number}번째): {Who(previous)} → {Who(next)}" + (string.IsNullOrEmpty(note) || !SteamEdition.NamesInLog ? "" : $" ({note})"));
            peerSilence.Clear(); lostPeers.Clear();
            if (next == Self)
            {
                ReadRoster();
                adoptReservations = true;
                if (ownWClaim != number) { ownWClaim = number; SteamMatchmaking.SetLobbyMemberData(Id(Match), "wclaim", ownWClaim.ToString()); }
            }
            else if (previous == Self) { reservations.Clear(); adoptReservations = false; startWanted = startFull = false; startWaitSince = -1; }
            publishedResv = "";
            waitingHandedTo = 0;
            lastHandoff = now;
            nextSuccessors = 0;   // (the note is the log's: a room does not say it, R1235)
            // The next host sets the room's door afresh.
            joinable = -1;
            if (notify) HostChanged?.Invoke(previous, next);
        }

        // R644: on a waiting room's host, the seated players it stopped hearing (ReportPeerSilence): each gives up
        // its seat (PresentNow leaves it out, so the reservations drop it - alone, its party stays) until Steam
        // takes it out of the room. A player whose link only dropped finds itself off the roster and leaves.
        void TrackLostPeers(float now)
        {
            if (!IsHost || Started) { peerSilence.Clear(); lostPeers.Clear(); return; }
            var members = Members(Match);
            lostPeers.RemoveWhere(id => !members.Contains(id));
            foreach (ulong id in peerSilence.Keys.Where(id => !members.Contains(id)).ToList()) peerSilence.Remove(id);
            foreach (var pair in peerSilence)
                if (pair.Value >= PeerLostAfter && lostPeers.Add(pair.Key))
                    Diagnose($"{Who(pair.Key)} 님의 신호가 {pair.Value:0.0}초 동안 없어 대기실 자리에서 뺌(Steam 방에는 아직 남아 있음)");
        }

        [Serializable] sealed class ReservationData { public Reservation[] groups; }
        [Serializable] sealed class Reservation { public ulong leader, party; public string ticket; public ulong[] members; public int team; public bool committed; public long until; }

        // The reservations as room data, so the next waiting-room host takes them
        // over. Deadlines travel as Steam server time: every PC's own clock differs.
        // R644: written whenever who holds which seat changes, not only at a handover (`force`): a host that
        // dies hands nothing over, and the next one starts from what the room has.
        void PublishReservations(bool force)
        {
            string shape = string.Join(";", reservations.Groups.Select(g => $"{g.Leader}:{g.Party}:{g.Ticket}:{g.Team}:{(g.Committed ? 1 : 0)}:{string.Join(",", g.Members)}"));
            if (!force && shape == publishedResv) return;
            publishedResv = shape;
            double server = ServerNow(); float local = Time.realtimeSinceStartup;
            var data = new ReservationData
            {
                groups = reservations.Groups.Select(g => new Reservation
                {
                    leader = g.Leader, party = g.Party, ticket = g.Ticket, members = g.Members, team = g.Team, committed = g.Committed,
                    until = (long)Math.Round(server + (g.Deadline - local))
                }).ToArray()
            };
            SetChanged("resv", JsonUtility.ToJson(data));
        }

        void LoadReservations()
        {
            var list = new List<TeamReservations.Group>();
            string text = Data(Match, "resv");
            double server = ServerNow(); float local = Time.realtimeSinceStartup;
            try
            {
                var data = string.IsNullOrEmpty(text) || text.Length > 8000 ? null : JsonUtility.FromJson<ReservationData>(text);
                if (data?.groups != null)
                    foreach (var r in data.groups)
                        if (r != null) list.Add(new TeamReservations.Group { Leader = r.leader, Party = r.party, Ticket = r.ticket, Members = r.members,
                                                                             Team = r.team, Committed = r.committed, Deadline = local + (r.until - server) });
            }
            catch (ArgumentException) { list.Clear(); }
            // Without the record (it never arrived), everyone seated keeps a seat of their own. R644: so does anyone
            // on the room's roster the record does not have (seated after it was last written).
            var listed = new HashSet<ulong>(list.Where(g => g != null && g.Members != null).SelectMany(g => g.Members));
            foreach (var p in Roster.Values)
                if (!listed.Contains(p.Id))
                    list.Add(new TeamReservations.Group { Leader = p.Id, Party = p.Id, Ticket = "seat:" + p.Id, Members = new[] { p.Id }, Team = p.Team, Committed = true, Deadline = local + 25 });
            reservations.Size = RoomSize; reservations.Rebalance = !privateRoom; reservations.Restore(list);
            // R694: and the spectators the room names.
            spectators.Clear(); spectatorSince.Clear();
            if (privateRoom) spectators.AddRange(SpectatorIds(Match));
            publishedResv = "";
        }

        // R644: the waiting room's order of succession, every 2 seconds like a running match's: the seated players'
        // machines, best first (the order ElectWaiting and the start compare by).
        void PublishWaitingSuccessors(HashSet<ulong> present, float now)
        {
            if (now < nextSuccessors || Owner(Match) != Self) return;
            nextSuccessors = now + 2;
            string text = HostElection.Encode(HostElection.RankAlone(Candidates(present).Where(c => c.Id != Self && Seated(c.Id, present))));
            if (text != Data(Match, "successors")) Set(Match, "successors", text);
        }

        // Every 2 seconds the host publishes the order it would hand over in, so
        // a crash (which leaves no time to decide) still has an agreed successor.
        // R1052: without the players its scene link stopped hearing (LivePeerLost).
        void PublishSuccessors(HashSet<ulong> present, float now)
        {
            if (now < nextSuccessors || Owner(Match) != Self) return;
            nextSuccessors = now + 2;
            string text = HostElection.Encode(RankNow(Heard(Candidates(present)).Where(c => c.Id != Self)));
            if (text != Data(Match, "successors")) Set(Match, "successors", text);
        }

        // R1149: best first, as the PCs run now - but by their machines alone until the race has settled, as the start weighs them:
        // while the scenes load a PC's frame rate says nothing (12-22: the slowest of four was handed a match as it loaded). Once the
        // start is set, those whose match scene is up before those still loading (a player who has just come back): a host simulates
        // nothing till its own is. Not before that: the start waits for its host's scene whoever that is, as it does for the one
        // chosen at the start, and a weaker one taken for being ready would hand the match on in the race's first seconds (ElectLive).
        List<ulong> RankNow(IEnumerable<HostElection.Candidate> candidates)
        {
            if (StartAt == 0) return HostElection.RankAlone(candidates);
            bool alone = SharedNow() < StartAt + LiveElectSettle;
            var order = new List<ulong>();
            foreach (var group in candidates.ToLookup(c => LoadPercent(c.Id) >= MatchStart.Ready).OrderByDescending(g => g.Key))
                order.AddRange(alone ? HostElection.RankAlone(group) : HostElection.Rank(group));
            return order;
        }

        // A host that has stayed slow for a while (FrameMonitor) hands the match
        // to a player with a clearly stronger machine instead of making everyone
        // lag (HostElection.Takeover says why machines, not frame rates).
        void CheckStruggle(HashSet<ulong> present, float now)
        {
            if (Owner(Match) != Self || MatchEnded || now - lastHandoff < StruggleCooldown) return;
            // R1149: one that has all but stopped (once the race has settled: a frame rate says nothing while the scenes load) is not
            // the machine its score says (HostFitness.AfterStall).
            bool stalled = stalledIn != Match && StartAt != 0 && SharedNow() >= StartAt + LiveElectSettle && frames.Stalled(now);
            if (!stalled && !frames.Struggling(now)) return;
            // R1052: nor to a player its scene link stopped hearing. R1149: nor to one whose match scene is still loading (back in
            // the match a moment ago): it could not simulate a thing until then.
            var candidates = Heard(Candidates(present)).Where(c => c.Id == Self || LoadPercent(c.Id) >= MatchStart.Ready).ToList();
            var me = Pick(candidates, Self);
            var others = candidates.Where(c => c.Id != Self).ToList();
            if (stalled)
            {
                // Only to one that runs well ahead of this PC right now, as its machine must be of the half: where the place is heavy
                // for everyone, a match that went from one crawling PC to the next would only be stopped once more each time.
                // (This PC at the pace of those seconds: its published fitness goes by the average over frames, which a few quick
                // ones after each stop bring back up.)
                me.BaseFitness = HostFitness.AfterStall(LocalFitness);
                me.Fitness = HostFitness.WithFrames(LocalFitness, Math.Max(frames.AverageMs, FrameMonitor.StallMs));
                double mine = HostElection.Rating(me);
                others = others.Where(c => HostElection.Rating(c) >= mine * HostElection.StruggleMargin).ToList();
            }
            ulong next = HostElection.Takeover(me, others, HostElection.StruggleMargin);
            if (next == 0) return;
            if (stalled)
            {
                // The room takes it for that from now on, so that the match does not come straight back. (Only now that the match
                // goes: a host nobody could relieve keeps its score, and with it the match when somebody leaves.)
                stalledIn = Match;
                Diagnose($"물리 담당인 이 PC가 {HostFitness.AfterStall(1000) / 10}% 성능으로 셈해짐: 평균 {frames.RealMs:0}ms 프레임이 {FrameMonitor.StallSeconds:0}초 넘게 이어짐");
            }
            HandOff(next, HostElection.Rank(candidates), Loc.F("물리 담당 PC가 느려져 {0} 님의 PC가 이어받습니다.", Name(next)));
        }

        // R536 (user 11-10, rule 4: "방에 존재하는 유저에 변동이 있을 때마다 제일 좋은 PC(CPU, GPU 통합)가 물리 담당 PC가 된다";
        // asked whether a better PC that comes into an empty seat of a running match should take the role at once:
        // "바로 넘기기"). R533 kept the host through a running match unless it left, went silent or stayed slow. Now
        // the host weighs the room again whenever the players who could carry the match change - seated, here, their
        // match scene loaded, their machine score known to the room - and hands the match to the best of them if that
        // PC is LiveMargin better (machines alone, as at the start: HostElection.StartHost).
        // Once for each change, not all the time: ratings move a little with the estimated pings, and a rule that
        // watched them would pass the role back and forth. Not around the shared start (the loading screens wait on
        // this host for it, R502), not right after a handover, not once the match is decided.
        void ElectLive(HashSet<ulong> present, float now)
        {
            if (Owner(Match) != Self || MatchEnded) return;
            // R1052: those this host's scene link still hears.
            var all = Heard(Candidates(present));
            var able = all.Where(c => c.Id == Self || (c.BaseFitness > 0 && LoadPercent(c.Id) >= MatchStart.Ready)).ToList();
            string electorate = HostElection.Encode(able.Select(c => c.Id));
            // A host that has just taken the match (the start, a handover) takes the room as it finds it: whoever
            // gave it the role had weighed them.
            if (liveElectorate == null) { liveElectorate = liveSeen = electorate; return; }
            if (electorate == liveElectorate) { liveSeen = electorate; return; }
            if (electorate != liveSeen) { liveSeen = electorate; liveSeenSince = now; }
            // Not before the match has run a moment past the shared start (every screen settles into it then), nor
            // right after a handover, nor before the change has stood a moment.
            if (StartAt == 0 || SharedNow() < StartAt + LiveElectSettle || now - lastHandoff < LiveElectCooldown || now - liveSeenSince < LiveElectSettle) return;
            liveElectorate = electorate;
            ulong next = HostElection.StartHost(Self, able, HostElection.LiveMargin);
            Debug.Log("[ChessFight] 물리 담당 정하기(경기 중): " + string.Join(" · ", able.Select(c =>
                $"{LogName(c.Id)}{(c.Id == Self ? "(지금 담당)" : "")} 성능 {(c.BaseFitness > 0 ? c.BaseFitness.ToString() : "측정 전")} 핑 {c.PingMs}")) +
                " → " + (next != Self ? $"{LogName(next)} 님에게 넘김" : "그대로"));
            if (next != Self) HandOff(next, HostElection.Rank(all), Loc.F("성능이 더 좋은 {0} 님의 PC가 물리 계산을 넘겨받습니다.", Name(next)));
        }

        void ResetHostState()
        {
            epoch = ownClaim = 0; publishedFit = publishedBase = 0; publishedLoc = publishedQuiet = ""; hostSilence = 0; hostSince = -1; orphanSince = -1;
            ownPast = ""; passOverSince = -1; passOverPlace = 0; livePeerSilence.Clear(); endWanted = false;
            waitingHandedTo = 0; handedAt = 0; wepoch = ownWClaim = 0; publishedWQuiet = publishedResv = ""; ownWPast = ""; ownerAwaySince = -1;
            ghost = 0; strandedSince = -1; peerSilence.Clear(); lostPeers.Clear(); unanswered = 0; unansweredAt = 0;
            adoptedSeats.Clear(); adoptedUntil = -1;
            nextFitPublish = nextSuccessors = nextOwnerFix = noteUntil = 0; lastHandoff = -1000; Note = "";
            liveElectorate = null; liveSeen = ""; liveSeenSince = 0;
            startWanted = adoptReservations = startFull = false; startWaitSince = -1; nextWaitElect = 0; lastWaitElection = "";
            heirlessSince = -1; doorOf = 0;
            joinable = -1;
            unseatedSince.Clear();
            Manager = lastManager = 0; asks.Clear(); asksDone.Clear();
            leavers.Clear(); leaveHolds.Clear(); leaveUndoneUntil = leaversHeardFrom = 0;
        }

        // ---- The seats of a started match (R538, Starters) ----

        // The players this match started with and the seats that stay theirs, as the room keeps them. Written once, at
        // the start; every host after reads the same list (rule 15: nothing of the match lives on the host PC alone).
        List<Starters.Seat> StartersOf() => Starters.Decode(Data(Match, "starters"));

        // The host's round in a started match: how many of each team are away, and whether Steam lets anyone into
        // the room - only while someone who may come back is away and the match is undecided. The room is never
        // offered to matchmaking again ("open" 0): nobody new comes into a started match (R538).
        // R1052: or a spectator it started with (WatcherIds) that is no longer watching (R697 strikes one who leaves).
        void PublishSeats()
        {
            var starters = StartersOf();
            int away0 = Starters.Away(starters, Roster.Keys, 0), away1 = Starters.Away(starters, Roster.Keys, 1);
            SetChanged("free0", away0.ToString()); SetChanged("free1", away1.ToString());
            SetChanged("open", "0");
            var watching = SpectatorIds(Match);
            bool watcherAway = WatcherIds(Match).Any(id => !watching.Contains(id));
            // R1223: a room of the public list keeps it open: Steam leaves a lobby nobody may join out of every search. Who comes
            // to take a seat now is turned away all the same (SeatLate).
            int door = (away0 + away1 > 0 || watcherAway) && !MatchEnded || RoomListed ? 1 : 0;
            if (joinable != door) { SteamMatchmaking.SetLobbyJoinable(Id(Match), door == 1); joinable = door; }
        }
        void SetChanged(string key, string value) { if (Data(Match, key) != value) Set(Match, key, value); }

        // R1011 (gap G of the 12-05 matchmaking load simulation): the waiting room's answers to seat requests
        // (grant_<leader>) of those no longer in it go. Nothing deleted them: every party that ever asked left about 60
        // bytes behind, and a room many asked of went past Steam's 8192 bytes of room data (k_cubChatMetadataMax) - 24
        // rooms in a 6,000-player rush, 125 at a steady 100 players a second. Whoever is in the room, leads a group
        // holding seats or watches keeps its answer; one who comes back asks again and is answered afresh.
        public const float GrantSweepEvery = 3;
        float nextGrantSweep;
        void ForgetGrants(float now)
        {
            if (now < nextGrantSweep) return;
            nextGrantSweep = now + GrantSweepEvery;
            var here = Members(Match);
            var keep = new HashSet<ulong>(reservations.Groups.Select(g => g.Leader));
            var gone = new List<string>();
            for (int i = 0, n = SteamMatchmaking.GetLobbyDataCount(Id(Match)); i < n; i++)
            {
                if (!SteamMatchmaking.GetLobbyDataByIndex(Id(Match), i, out string key, 256, out _, 8192) || key == null ||
                    !key.StartsWith("grant_", StringComparison.Ordinal) || !ulong.TryParse(key.Substring(6), out ulong id)) continue;
                if (!here.Contains(id) && !keep.Contains(id) && !spectators.Contains(id)) gone.Add(key);
            }
            foreach (string key in gone) SteamMatchmaking.DeleteLobbyData(Id(Match), key);
            if (gone.Count > 0) Diagnose($"방에 없는 사람의 자리 요청 답 {gone.Count}개 지움");
        }

        // A seat request in a started match: only from a player the match started with, for themselves alone, and
        // they get the seat they had (team and place). Anyone else - a searcher with a stale result, a room's number
        // typed in, a made-up member - is refused, and so is everyone once the match is decided.
        void SeatLate(ulong sender, Request request)
        {
            string grant = "grant_" + sender;
            // The same request again while its answer is on the way.
            if (Roster.ContainsKey(sender)) { Set(Match, grant, request.ticket + "|ok"); return; }
            // R1052: a spectator the match started with, back to watch (its game crashed or was closed meanwhile): its
            // spectator's seat again, off the roster. Asked again, it is simply answered.
            var watching = SpectatorIds(Match);
            if (watching.Contains(sender)) { Set(Match, grant, request.ticket + "|ok"); return; }
            if (TeamReservations.ValidRequest(sender, request.party, request.ticket, request.members) && request.members.Length == 1 &&
                !MatchEnded && !Starters.SeatOf(StartersOf(), sender, out _) && WatcherIds(Match).Contains(sender))
            {
                watching.Add(sender);
                Set(Match, "spec", SpectatorText(watching));
                Set(Match, grant, request.ticket + "|ok");
                Diagnose($"나갔던 {Who(sender)} 님이 관전석으로 돌아옴");
                PublishSeats();
                return;
            }
            if (!TeamReservations.ValidRequest(sender, request.party, request.ticket, request.members) || request.members.Length != 1 ||
                MatchEnded || !Starters.SeatOf(StartersOf(), sender, out var seat) ||
                Roster.Values.Any(p => p.Team == seat.Team && p.Slot == seat.Slot))
            { Set(Match, grant, request.ticket + "|full"); return; }
            Roster[sender] = PawnMotor.Spawn(sender, seat.Team, seat.Slot);
            Set(Match, grant, request.ticket + "|ok");
            Diagnose($"나갔던 {Who(sender)} 님이 자기 자리로 돌아옴");
            NoteArrivals(new[] { sender });
            PublishMembers();
            PublishSeats();
        }

        // "○○ 님이 경기에 돌아왔습니다" for players seated again in a started match.
        void NoteArrivals(IEnumerable<ulong> ids)
        {
            var list = ids.Where(id => id != Self).ToList();
            if (list.Count == 0) return;
            Note = list.Count == 1 ? Loc.F("{0} 님이 경기에 돌아왔습니다.", Name(list[0])) : Loc.F("{0}명이 경기에 돌아왔습니다.", list.Count);
            noteUntil = Time.realtimeSinceStartup + 6;
        }
        // A public search goes on to the next room; anything else ends with `alone`, the reason for the player.
        // R503 [7]: also a room joined by its number. Its party asked for that room only, but a public one turned the
        // refusal into a public search for the party's own mode, and a party with bots (release builds) was refused
        // by every public host, searched again for ever, or made a public room of its own with the bots in it.
        void RetryAdmission(string message, string alone = null)
        {
            if (TurnedAway(Match, alone ?? message)) return;   // R1223
            if (IsLeader && Searching && !privateRoom && !joinedByNumber)
            {
                if (Match != 0) avoidRooms[Match] = Time.realtimeSinceStartup + AvoidRoomFor;
                Diagnose("방에서 나와 다른 방을 찾음: " + message);
                LeaveMatchInternal(withParty: true); Set(Party, "route", "search"); Status = message; nextSearch = Time.realtimeSinceStartup + UnityEngine.Random.Range(1f, 3f);
            }
            else Fail(alone ?? message);
        }
        // A line someone typed, from the lobby it arrived in.
        void Hear(ulong lobby, ulong sender, string wire)
        {
            if (!ChatText.TryDecode(wire, out var channel, out int team, out string text)) return;
            // Party lines count only in the party lobby, match lines only in the match room.
            if ((channel == ChatChannel.Party) != (lobby == Party)) return;
            // Every PC in the room receives team lines: show only our own team's, and
            // only from someone on that team.
            if (channel == ChatChannel.Team &&
                (!Roster.TryGetValue(Self, out var me) || me.Team != team ||
                 !Roster.TryGetValue(sender, out var them) || them.Team != team)) return;
            ChatRooms();
            // R1183: a player put out of the room is not heard in it any more, and nobody fills the chat (the sender's own one
            // line a second is only in its own copy of the game). Steam may hand over a few lines at once: hence the burst.
            if (sender != Self)
            {
                if (lobby == Match && !Roster.ContainsKey(sender) && KickedIds(Match).Contains(sender)) return;
                chatAsks.TryGetValue(sender, out var asks);
                bool heard = asks.Take(Time.realtimeSinceStartup, ChatText.Burst, 1 / ChatText.MinInterval);
                chatAsks[sender] = asks;
                if (!heard) return;
            }
            // R1166: a first line said right on coming in stands after the note that they came, not before it.
            if (channel == ChatChannel.Party ? !chatPartyMembers.Contains(sender) : chatMatchLive && Started && !chatMatchPlayers.Contains(sender)) FollowChat();
            Chat.Add(channel, sender, ChatName(sender), text, false, sender == Self, Time.realtimeSinceStartup);
        }
        // R1166: whether a line from this player counts: in the room now, or a moment ago. "수고하셨습니다" and out: Steam hands
        // the line over together with the leaving, its member list already without the player, and the line was dropped. Nor
        // does a member Steam does not list yet (R689) go unheard: the host's roster names them. Lines only, never a request.
        bool ChatsHere(ulong lobby, ulong sender) =>
            (lobby == Party && chatParty == Party && chatPartyMembers.Contains(sender)) ||
            (lobby == Match && ((chatMatch == Match && chatMatchMembers.Contains(sender)) || Roster.ContainsKey(sender)));
        // The name on a line and in the notes: the one the player chose, also just after they left.
        string ChatName(ulong id)
        {
            if (Nick(Match, id) == "" && Nick(Party, id) == "" && chatNicks.TryGetValue(id, out string nick))
                return StreamerMode.Name(id, nick, id == Self);
            return Name(id);
        }
        void KeepNicks(ulong lobby, IEnumerable<ulong> members)
        {
            foreach (ulong id in members)
            {
                if (id == Self) continue;
                string nick = Nick(lobby, id);
                if (nick != "") chatNicks[id] = nick;
                else if (Nick(Match, id) == "" && Nick(Party, id) == "") chatNicks.Remove(id);
            }
        }
        // A new party or a new match room starts its channels afresh.
        void ChatRooms()
        {
            if (chatParty != Party)
            {
                chatParty = Party;
                Chat.Clear(ChatChannel.Party);
                chatPartyMembers.Clear();
                if (Party != 0) chatPartyMembers.UnionWith(Members(Party));
            }
            if (chatMatch != Match)
            {
                chatMatch = Match;
                Chat.Clear(ChatChannel.All); Chat.Clear(ChatChannel.Team);
                chatMatchPlayers.Clear(); chatMatchMembers.Clear(); chatMatchLive = false;
            }
        }
        // Notices in the log: who joined or left the party, and, once a match has
        // started, who left it or took an empty seat. Bots come and go silently.
        void FollowChat()
        {
            ChatRooms();
            double now = Time.realtimeSinceStartup;
            if (Party != 0)
            {
                var members = Members(Party);
                foreach (ulong id in members.Except(chatPartyMembers).OrderBy(x => x))
                    Chat.Add(ChatChannel.Party, 0, "", Loc.F("{0} 님이 파티에 들어왔어요", ChatName(id)), true, false, now);
                foreach (ulong id in chatPartyMembers.Except(members).OrderBy(x => x))
                    Chat.Add(ChatChannel.Party, 0, "", Loc.F("{0} 님이 파티를 나갔어요", ChatName(id)), true, false, now);
                chatPartyMembers.Clear(); chatPartyMembers.UnionWith(members);
                KeepNicks(Party, members);
            }
            if (Match != 0)
            {
                chatMatchMembers.Clear(); chatMatchMembers.UnionWith(Members(Match));
                KeepNicks(Match, chatMatchMembers);
            }
            if (Match == 0 || !Started) return;
            var players = new HashSet<ulong>(Roster.Keys.Where(id => !BotIdentity.IsBot(id)));
            if (chatMatchLive)
            {
                foreach (ulong id in players.Except(chatMatchPlayers).OrderBy(x => x))
                    Chat.Add(ChatChannel.All, 0, "", Loc.F("{0} 님이 빈자리에 들어왔어요", ChatName(id)), true, false, now);
                foreach (ulong id in chatMatchPlayers.Except(players).OrderBy(x => x))
                    Chat.Add(ChatChannel.All, 0, "", Loc.F("{0} 님이 경기를 나갔어요", ChatName(id)), true, false, now);
            }
            chatMatchLive = true;
            chatMatchPlayers.Clear(); chatMatchPlayers.UnionWith(players);
        }
        void SendRequest(Request request)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(request));
            if (Match != 0 && bytes.Length <= chatBuffer.Length) SteamMatchmaking.SendLobbyChatMsg(Id(Match), bytes, bytes.Length);
        }
        // Lobby chat carries two things: what players type (ChatText, in the party
        // lobby and the match room) and, in the match room only, seat requests for
        // the host as JSON.
        void OnChat(LobbyChatMsg_t c)
        {
            ulong lobby = c.m_ulSteamIDLobby;
            if (lobby == 0 || (lobby != Match && lobby != Party)) return;
            int length = SteamMatchmaking.GetLobbyChatEntry(Id(lobby), (int)c.m_iChatID, out CSteamID sender, chatBuffer, chatBuffer.Length, out EChatEntryType type);
            if (length <= 0 || length >= chatBuffer.Length || type != EChatEntryType.k_EChatEntryTypeChatMsg) return;
            string text = Encoding.UTF8.GetString(chatBuffer, 0, length);
            bool member = Members(lobby).Contains(sender.m_SteamID);
            if (text.StartsWith(ChatText.Prefix, StringComparison.Ordinal))
            { if (member || ChatsHere(lobby, sender.m_SteamID)) Hear(lobby, sender.m_SteamID, text); return; }
            if (!member || lobby != Match || !IsHost) return;
            // Only the room's owner can grant a seat. A host still waiting for
            // ownership (HOST.md; since R159 in a waiting room too) leaves requests
            // to the joiner's next try, two seconds later.
            if (Owner(Match) != Self) return;
            // R1011 (gap A of the 12-05 matchmaking load simulation): nor does a host the waiting room was just handed to
            // grant (or start) anything before its next poll has read the last host's books (adoptReservations). It
            // used to grant from its own empty books: the party took seats the room did not have, its roster left the
            // others out, and once the books were read LoadReservations made each of that party's people a seat of its
            // own and dropped those still on their way - the party split, a public room started short of full, a leader
            // was pulled out of a match that had just started. The joiner asks again two seconds later.
            if (adoptReservations && !Started) return;
            // R1183: the game asks a few times a second at the very most; a flood of asks is not read.
            requestAsks.TryGetValue(sender.m_SteamID, out var asksLeft);
            bool taken = asksLeft.Take(Time.realtimeSinceStartup, 40, 10);
            requestAsks[sender.m_SteamID] = asksLeft;
            if (!taken) return;
            Request request;
            try { request = JsonUtility.FromJson<Request>(text); }
            catch (ArgumentException) { return; }
            if (request == null) return;
            // R533: the manager's word to the host (start, a bot, a player put out, the role handed on).
            if (request.kind == "manage") { Manage(sender.m_SteamID, request); return; }
            // R1150: a player who has called its matching off asks to go (SteamSession.Leave.cs).
            if (request.kind == "leave") { HearLeaving(sender.m_SteamID, request, Time.realtimeSinceStartup); return; }
            if (request.kind != "reserve" || string.IsNullOrEmpty(request.ticket) || request.ticket.Length > 64) return;
            // R533: nobody the manager put out of this room comes back into it.
            if (request.members != null && KickedIds(Match).Overlaps(request.members))
            { Set(Match, "grant_" + sender.m_SteamID, request.ticket + "|full"); return; }
            // The host enforces M6 too, whatever the joining client decided.
            if (!privateRoom && !AllowPublicBots && request.members != null && request.members.Any(BotIdentity.IsBot))
            { Set(Match, "grant_" + sender.m_SteamID, request.ticket + "|bots"); return; }
            if (Started) { SeatLate(sender.m_SteamID, request); return; }
            bool? ok = SeatParty(sender.m_SteamID, request);
            if (ok == null) return;
            Set(Match, "grant_" + sender.m_SteamID, request.ticket + (ok == true ? "|ok" : "|full"));
            // R1138: the books go out with the answer (they followed at the next poll): a host that took the room over in
            // between had the seats the party had left before.
            if (ok == true) { PublishRoster(); PublishReservations(false); }
        }
        // The waiting room's host seats a party that asks (its own as well, PollMatch). Null: not yet - it asks again in two
        // seconds.
        bool? SeatParty(ulong sender, Request request)
        {
            float now = Time.realtimeSinceStartup;
            // R1138 (gap P, TeamReservations.CameBack): the sender has left this room and come back, and the books still have the
            // seats it left. Those go first, and the party is seated like any other that comes in. (Its answer already in
            // the room: the same request again - a party seated apart sits under other tickets than its own.)
            if (Data(Match, "grant_" + sender) != request.ticket + "|ok" && (reservations.CameBack(sender, request.ticket) || spectators.Contains(sender)) &&
                TeamReservations.ValidRequest(sender, request.party, request.ticket, request.members) && !reservations.CoolingDown(sender, now))
            {
                // One of its people is still in the room, on its way out: it would count as arrived in the new seat and lose
                // that one as it goes.
                var here = Members(Match);
                if (request.members.Any(id => id != sender && here.Contains(id))) return null;
                if (reservations.LetGo(sender, request.party, request.ticket, request.members))
                {
                    Diagnose($"돌아온 파티의 옛 자리를 거두고 다시 앉힘: {Who(sender)} 님 파티 {request.members.Length}명");
                    // They left: nobody's Steam is late in listing them (HoldAdoptedSeats).
                    adoptedSeats.ExceptWith(request.members);
                    if (spectators.RemoveAll(id => Array.IndexOf(request.members, id) >= 0) > 0)
                    {
                        foreach (ulong id in request.members) spectatorSince.Remove(id);
                        PublishSpectators();
                    }
                }
            }
            // R694: a room a player made takes a party apart rather than turn it away, and past twelve as spectators.
            // R1223: in a public room bots give way to it (SteamSession.Rooms.cs).
            return (RoomListed ? reservations.ReserveOverBots(sender, request.party, request.ticket, request.members, now, out _)
                               : reservations.Reserve(sender, request.party, request.ticket, request.members, now, out _)) || (privateRoom && SeatApart(sender, request, now));
        }
        void PublishRoster()
        {
            Roster.Clear(); var present = PresentNow(); int[] slots = { 0, 0 };
            foreach (var g in reservations.Groups)
                foreach (ulong id in g.Members)
                {
                    int slot = slots[g.Team]++;
                    if (present.Contains(id) || BotIdentity.IsBot(id)) Roster[id] = PawnMotor.Spawn(id, g.Team, slot);
                }
            Set(Match, "free0", (reservations.Size - reservations.Used(0)).ToString()); Set(Match, "free1", (reservations.Size - reservations.Used(1)).ToString());
            // R1011: the largest party the room can still seat whole, moving parties across if it may (what searches compare).
            SetChanged("fit", reservations.MostThatFits.ToString());
            TellGone();   // (R1197, SteamSession.Answers.cs)
            PublishMembers();
        }
        void PublishMembers()
        {
            Set(Match, "roster", JsonUtility.ToJson(new RosterData { members = Roster.Values.Select(p => new Member { id = p.Id, team = p.Team, slot = p.Slot }).ToArray() }));
        }
        void ReadRoster()
        {
            string data = Data(Match, "roster"); if (string.IsNullOrEmpty(data) || data.Length > 4096) return;
            try
            {
                var parsed = JsonUtility.FromJson<RosterData>(data);
                if (parsed?.members == null || parsed.members.Length > 12 || parsed.members.Select(p => p.id).Distinct().Count() != parsed.members.Length || parsed.members.Any(p => p.id == 0 || p.team < 0 || p.team > 1 || p.slot < 0 || p.slot > 5)) return;
                Roster.Clear(); foreach (var p in parsed.members) Roster[p.id] = PawnMotor.Spawn(p.id, p.team, p.slot);
            }
            catch (ArgumentException) { }
        }
        // The manager's "게임 시작" (R533): at once on a manager that hosts the room, else asked of the host until the
        // room has started or can no longer start.
        public void StartGame()
        {
            if (!IsManager) return;
            if (IsHost) { StartNow(); return; }
            if (CanStartGame) Ask("start");
        }
        void StartNow()
        {
            // A private test needs two pawns; bots count, so one tester plus a bot works.
            if (!HostCanStart) { startWanted = false; startWaitSince = -1; return; }
            // The host role goes to the PC that can carry the match best, if that
            // is clearly not the room's creator. Nothing is simulated yet, so this
            // is the cheapest moment to move it. The record is written before the
            // phase, so a client that sees "playing" already sees the right host,
            // and ownership moves last, because after it only the new host can write.
            var present = Members(Match);
            // R697: the match goes to a PC that plays in it; a spectator's hosts it only when nobody plays (bots alone).
            bool playing = Roster.Keys.Any(id => !BotIdentity.IsBot(id));
            var candidates = playing ? Candidates(present).Where(c => Roster.ContainsKey(c.Id)).ToList() : Candidates(present).Where(c => c.Id == Self).ToList();
            float now = Time.realtimeSinceStartup;
            // R159: a player who has only just come in (the last seat filling the room
            // starts it in the same poll) has not published its machine score yet and
            // would count as unknown, so the room's creator kept the role over a
            // stronger PC. The start waits a moment for it (PollMatch calls again).
            // A host not measured itself has nothing to compare with: no waiting then.
            var unknown = LocalFitness > 0 ? candidates.Where(c => c.Id != Self && HostElection.Unknown(c)).ToList() : new List<HostElection.Candidate>();
            if (unknown.Count > 0)
            {
                if (startWaitSince < 0) startWaitSince = now;
                if (now - startWaitSince < StartFitnessWait) { startWanted = true; return; }
            }
            startWanted = false; startWaitSince = -1;
            Started = true;
            // R1052: nothing a scene link said in a match before this one (a room that opens again, R1048) counts here.
            livePeerSilence.Clear();
            var ranked = HostElection.RankAlone(candidates);   // (R1149: the first order of succession too - RankNow)
            // R644: as in the waiting room - a room that has already moved its host moves it again only for a clearly better PC.
            // R697: a host in a spectator's seat hands the match to the best PC that plays.
            ulong next = !playing || Roster.ContainsKey(Self) ? HostElection.StartHost(Self, candidates, WaitingMoveMargin) : ranked.Count > 0 ? ranked[0] : Self;
            Debug.Log("[ChessFight] 물리 담당 정하기(경기 시작): " + string.Join(" · ", candidates.Select(c =>
                $"{LogName(c.Id)}{(c.Id == Self ? "(지금 담당)" : "")} 성능 {c.BaseFitness} 지금 {c.Fitness} 핑 {c.PingMs}")) +
                $" → {LogName(next)}" + (unknown.Count > 0 ? $" (성능을 {StartFitnessWait:0}초 기다려도 모름: {string.Join(", ", unknown.Select(c => LogName(c.Id)))})" : ""));
            epoch = 1;
            Set(Match, "host", next.ToString()); Set(Match, "epoch", "1");
            Set(Match, "successors", HostElection.Encode(ranked.Where(id => id != next)));
            // R538: the match is these players' from here on (Starters): the size each team starts with ("seats", the
            // room's seats of rule 1-1) and who they are, with their seats ("starters") - the only ones who may come
            // back if they leave. Nobody has left yet, so the room closes to searches and joins.
            Set(Match, "seats", Starters.EncodeCapacity(Roster.Values.Count(p => p.Team == 0), Roster.Values.Count(p => p.Team == 1)));
            Set(Match, "starters", Starters.Encode(Roster.Values.Where(p => !BotIdentity.IsBot(p.Id)).OrderBy(p => p.Team).ThenBy(p => p.Slot)
                                                         .Select(p => new Starters.Seat { Id = p.Id, Team = p.Team, Slot = p.Slot })));
            // R1052: and the spectators it starts with ("watchers"), who may come back to watch as the starters may to play.
            Set(Match, "watchers", SpectatorText(spectators.Where(id => !BotIdentity.IsBot(id))));
            PublishSeats();
            // R548: when it started, written with the phase, for the entrance screens' course reveal (BegunAt).
            Set(Match, "begun", MatchStart.FormatTime(SharedNow()));
            Set(Match, "phase", "playing");
            hostSince = lastHandoff = now;
            if (next == Self) return;
            // R644: the room itself moves once the new host has answered (FollowHost step 3): the record above has
            // then reached Steam, which a change of owner sent in the same breath could overtake.
            ChangeHost(next, 1, Loc.F("성능이 더 좋은 {0} 님의 PC가 물리 계산을 맡습니다.", Name(next)));
        }

        // ---- The room's manager (R533) ----

        // Everyone reads the manager from the room: the player on record while they are in it.
        void FollowManager(HashSet<ulong> present)
        {
            ulong record = ParseId(Data(Match, "manager"));
            ulong seen = record != 0 && (record == Self || present.Contains(record)) ? record : 0;
            if (seen == Manager) return;
            Manager = seen;
            if (seen == 0) return;
            if (lastManager != 0 && lastManager != seen)
            {
                Diagnose($"방장(관리) 바뀜: {Who(lastManager)} → {Who(seen)}");
                Note = seen == Self ? Loc.T("이 PC가 방장이 되었습니다. 게임 시작과 방 관리를 맡아요.") : Loc.F("방장이 {0} 님으로 바뀌었습니다.", Name(seen));
                noteUntil = Time.realtimeSinceStartup + 6;
            }
            lastManager = seen;
        }

        // The host keeps the room's manager a player who is here: the one on record while they stay, else the next
        // (a manager that left, crashed, or lost its seat). Only the room's owner can write it.
        void KeepManager(HashSet<ulong> present)
        {
            ulong record = ParseId(Data(Match, "manager"));
            if (record != 0 && (record == Self || present.Contains(record)) && (Roster.ContainsKey(record) || spectators.Contains(record))) return;
            ulong next = NextManager(present, 0);
            if (next != record) Set(Match, "manager", next == 0 ? "" : next.ToString());
        }

        // Who manages next: the player seated longest, as far as the seats tell - the lowest seat number, white before
        // black (seats are given out in the order parties came) - of the people in the room.
        ulong NextManager(HashSet<ulong> present, ulong not)
        {
            ulong seated = Roster.Values.Where(p => p.Id != not && !BotIdentity.IsBot(p.Id) && (p.Id == Self || present.Contains(p.Id)))
                                 .OrderBy(p => p.Slot).ThenBy(p => p.Team).ThenBy(p => p.Id).Select(p => p.Id).FirstOrDefault();
            // R695: with nobody seated, the first spectator (a room is never left without someone to manage it while
            // anyone is in it).
            return seated != 0 ? seated : Spectators.FirstOrDefault(id => id != not && (id == Self || present.Contains(id)));
        }

        // A manager on its way out of a room it can write names the next one itself; otherwise the host does on its
        // next poll (KeepManager).
        void LeaveManagerBehind(HashSet<ulong> present)
        {
            if (Owner(Match) != Self || ParseId(Data(Match, "manager")) != Self) return;
            ulong next = NextManager(present, Self);
            Set(Match, "manager", next == 0 ? "" : next.ToString());
        }

        // "양도": the manager hands the role to another player in the room, before the start or in the match.
        public bool CanGiveManager(ulong id) =>
            IsManager && id != 0 && id != Self && !BotIdentity.IsBot(id) && Roster.ContainsKey(id) && Members(Match).Contains(id);
        public void GiveManager(ulong id)
        {
            if (!CanGiveManager(id)) return;
            if (IsHost && Owner(Match) == Self) GiveManagerNow(id); else Ask("give", id);
        }
        void GiveManagerNow(ulong id)
        {
            if (BotIdentity.IsBot(id) || !Roster.ContainsKey(id) || !Members(Match).Contains(id)) return;
            Set(Match, "manager", id.ToString());
        }

        // "내보내기": the manager puts a player out of the waiting room - with the party they came with (a party sits
        // together, rule 8), and none of them comes back into this room. Not once the match has started (a manager
        // could put the other team out), not the manager's own party (they leave the party instead), not a bot (the
        // bot tools take those out).
        public const string KickedMessage = "방장이 방에서 내보냈습니다.";
        public bool CanKick(ulong id) =>
            ManagesRoom && (privateRoom || AllowPublicBots) && id != 0 && id != Self && !BotIdentity.IsBot(id) && (Roster.ContainsKey(id) || IsSpectator(id)) && !(Party != 0 && Members(Party).Contains(id));
        public void Kick(ulong id)
        {
            if (!CanKick(id)) return;
            if (IsHost) KickNow(id); else Ask("kick", id);
        }
        void KickNow(ulong id)
        {
            // R1183: nobody puts a stranger out of a room matchmaking made (its first player is its "manager"), as with its bots.
            if (!RunsRoom || !(privateRoom || AllowPublicBots)) return;
            // R694: a spectator is put out alone.
            if (spectators.Contains(id) && id != ParseId(Data(Match, "manager")))
            {
                var out_ = KickedIds(Match).ToList();
                if (!out_.Contains(id)) out_.Add(id);
                if (out_.Count > KickedKept) out_.RemoveRange(0, out_.Count - KickedKept);
                Set(Match, "kicked", string.Join(",", out_.Select(x => x.ToString(CultureInfo.InvariantCulture))));
                Diagnose($"방장이 내보냄: {Who(id)} (관전석)");
                spectators.Remove(id); spectatorSince.Remove(id);
                PublishSpectators();
                return;
            }
            var group = reservations.Find(id);
            ulong manager = ParseId(Data(Match, "manager"));
            if (group == null || BotIdentity.IsBot(id) || Array.IndexOf(group.Members, manager) >= 0) return;
            var list = KickedIds(Match).ToList();
            foreach (ulong member in group.Members)
                if (!BotIdentity.IsBot(member) && !list.Contains(member)) list.Add(member);
            if (list.Count > KickedKept) list.RemoveRange(0, list.Count - KickedKept);
            Set(Match, "kicked", string.Join(",", list.Select(x => x.ToString(CultureInfo.InvariantCulture))));
            Diagnose($"방장이 내보냄: {Who(id)}" + (group.Members.Length > 1 ? $" (파티 {group.Members.Length}명 함께)" : ""));
            reservations.Remove(group.Leader);
            Set(Match, "grant_" + group.Leader, group.Ticket + "|full");
            PublishRoster();
        }
        // Who a room's manager has put out, as the room says.
        static HashSet<ulong> KickedIds(ulong lobby)
        {
            var ids = new HashSet<ulong>();
            foreach (string part in Data(lobby, "kicked").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                if (ids.Count < KickedKept && ulong.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out ulong id) && id != 0) ids.Add(id);
            return ids;
        }

        // The manager's ask, on its way to the host: sent now and again until it is done or no longer makes sense - a
        // start until the room starts (the host may be waiting for the room to become its own, or for a player to be
        // seated), anything else a few times.
        void Ask(string op, ulong target = 0, int team = 0)
        {
            float until = Time.realtimeSinceStartup + (op == "start" ? 12f : 2.5f);
            // The same thing asked again while it is on its way (a second click) only keeps it going; a bot more is
            // one more each time.
            // R694: a seat asked for again replaces the one on its way.
            if (op == "seat" || op == "move" || op == "rules" || op == "course" || op == "mode" || op == "size" || op == "list" || op == "bottype" || op == "botlevel") asks.RemoveAll(a => a.Op == op && a.Target == target);
            bool once = op == "start" || op == "give" || op == "kick" || op == "fill" || op == "clearbots";
            var same = once ? asks.Find(a => a.Op == op && a.Target == target) : null;
            if (same != null) { same.Until = until; return; }
            // Numbered upwards for good, across rooms and runs: the host does each number once.
            askSeq = Math.Max(askSeq + 1, (int)((long)ServerNow() & 0x3FFFFFFF));
            asks.Add(new PendingAsk { Op = op, Target = target, Team = team, Seq = askSeq, Until = until });
        }
        void SendAsk(float now)
        {
            if (asks.Count == 0) return;
            // R694: a player's own seat is anyone's to ask; the rest is the manager's.
            if (!IsManager) asks.RemoveAll(a => a.Op != "seat");
            if (asks.Count == 0) return;
            asks.RemoveAll(a => (a.Op == "mode" && MatchMode?.Key == GameModes.RoomModes[a.Team].Key) || (a.Op == "size" && RoomSize == a.Team) || (a.Op == "list" && RoomListed == (a.Team == 1)));
            asks.RemoveAll(a => now > a.Until || (a.Op == "start" && !CanStartGame));
            foreach (var ask in asks)
            {
                if (now < ask.Next) continue;
                ask.Next = now + 1;
                SendRequest(new Request { kind = "manage", op = ask.Op, target = ask.Target, team = ask.Team, seq = ask.Seq });
            }
        }

        // The host does what the manager asked. Only the manager's word counts, each ask once; one the room is not
        // ready for yet (a host that has just taken it over, a start that cannot happen yet) waits for its repeat.
        void Manage(ulong sender, Request request)
        {
            // R694: "seat" is a player's own move and anyone in the room may ask it; everything else is the manager's.
            bool own = request.op == "seat";
            if ((!own && sender != ParseId(Data(Match, "manager"))) || request.seq <= 0 || string.IsNullOrEmpty(request.op)) return;
            if (!Started && adoptReservations) return;
            if (!asksDone.TryGetValue(sender, out var done)) asksDone[sender] = done = new HashSet<int>();
            if (done.Contains(request.seq)) return;
            switch (request.op)
            {
                case "start":
                    if (Started) break;
                    if (!HostCanStart) return;
                    StartNow();
                    break;
                case "give": GiveManagerNow(request.target); break;
                case "kick": KickNow(request.target); break;
                case "rules": SetRulesNow(request.team); break;
                case "course": SetCourseNow(request.team); break;
                case "mode": SetRoomModeNow(request.team); break;
                case "size": SetRoomSizeNow(request.team); break;
                case "list": SetListedNow(request.team == 1); break;   // R1223
                case "bottype": SetBotPickNow((int)Math.Min(request.target, (ulong)int.MaxValue), false, request.team); break;
                case "botlevel": SetBotPickNow((int)Math.Min(request.target, (ulong)int.MaxValue), true, request.team); break;
                case "seat": SeatNow(sender, request.team); break;
                case "move": SeatNow(request.target, request.team); break;
                case "fill": if (privateRoom || AllowPublicBots) FillNow(); break;
                case "addbot": if (privateRoom || AllowPublicBots) AddRoomBotNow(); break;
                case "clearbots": ClearRoomBotsNow(); break;
                case "addtest": AddTestBotNow(request.team); break;
                case "removetest": RemoveTestBotNow(request.team); break;
                default: return;
            }
            if (done.Count >= 64) done.Clear();
            done.Add(request.seq);
        }

        // ---- Coming back into the match this player left (R538) ----

        // The game keeps the match to come back to between runs (PlayerPrefs) through these two.
        public Func<string> LoadRejoin { get; set; }
        public Action<string> SaveRejoin { get; set; }
        public const float RejoinPoll = 3f;
        public const string RejoinRefused = "그 경기에는 돌아갈 수 없습니다(경기가 끝났거나 이 계정이 시작 멤버가 아닙니다).";
        ulong RejoinTarget
        {
            get
            {
                if (!rejoinLoaded) { rejoinLoaded = true; rejoinMatch = ParseId(LoadRejoin != null ? LoadRejoin() : ""); }
                return rejoinMatch;
            }
        }
        // The started match this player may go back into right now, 0 for none: it started that match, is not in a
        // room, the match is still running and undecided, on this game version. Nothing else counts - not a stop on
        // matchmaking (going back to the match one left is not matchmaking), not the party.
        public ulong RejoinMatch
        {
            get
            {
                ulong lobby = RejoinTarget;
                if (!Online || lobby == 0 || Match != 0 || pending || Searching || rejoinGone) return 0;
                // A party member goes back while its party is idle or still in that match - not while its leader has
                // the party in a search or another room (the party's seats there wait for this player).
                if (!IsLeader && Party != 0 && Route(Party) != "idle" && Route(Party) != lobby.ToString(CultureInfo.InvariantCulture)) return 0;
                if (Data(lobby, "kind") != "match" || Data(lobby, "phase") != "playing" || Data(lobby, "ended") == "1" || !BeatFresh(Data(lobby, "beat")) ||
                    Data(lobby, "protocol") != Protocol || Data(lobby, "build") != Build || !KnownMode(lobby)) return 0;
                return StartedWith(lobby) ? lobby : 0;
            }
        }
        // This player started that match - or, R1052, watched it from the start (WatcherIds).
        bool StartedWith(ulong lobby) =>
            Starters.SeatOf(Starters.Decode(Data(lobby, "starters")), Self, out _) || WatcherIds(lobby).Contains(Self);
        public bool CanRejoin => RejoinMatch != 0;
        // The mode of that match, for the lobby's button; null when there is none.
        public GameModeInfo RejoinMode => CanRejoin ? GameModes.Resolve(Data(RejoinTarget, "mode")) : null;

        // "경기로 돌아가기": back into the room, to ask its host for the seat that is still this player's. Alone: a
        // party that also left comes back one by one, each by their own button.
        public void Rejoin()
        {
            ulong lobby = RejoinMatch;
            if (lobby == 0) return;
            Error = ""; rejoining = true; joinedByNumber = false; candidates.Clear();
            ticket = Guid.NewGuid().ToString("N");
            Status = Loc.T("나갔던 경기로 돌아가는 중...");
            Diagnose($"나갔던 경기 {lobby}(으)로 돌아감");
            Join(lobby, false);
        }
        void ForgetRejoin()
        {
            if (rejoinMatch == 0 && rejoinLoaded) return;
            rejoinMatch = 0; rejoinLoaded = true; rejoinGone = false; rejoinUnanswered = 0;
            SaveRejoin?.Invoke("");
        }
        // Seated in a started match: that is the one to come back to. In the lobby: ask Steam about it now and
        // again, and let it go once it is over, gone, or no longer lists this player.
        void TrackRejoin(float now)
        {
            if (Match != 0)
            {
                // R1052: a spectator's match too.
                if (!Started || !(Roster.ContainsKey(Self) || IsSpectator(Self))) return;
                // R683: nor a match whose result this PC has seen. The room's own mark may still be on its way (only
                // the room's owner writes it), and a player who left in that moment was offered the way back into a
                // match that was over (the 11-15 build test, where the mark was never written at all).
                if (MatchEnded || resultSeen == Match) { ForgetRejoin(); return; }
                if (RejoinTarget == Match) { if (admitted) rejoinUnanswered = 0; return; }
                rejoinMatch = Match; rejoinLoaded = true; rejoinGone = false; rejoinUnanswered = 0;
                SaveRejoin?.Invoke(Match.ToString(CultureInfo.InvariantCulture));
                return;
            }
            ulong lobby = RejoinTarget;
            if (lobby == 0 || pending) return;
            if (rejoinGone) { ForgetRejoin(); return; }
            // What Steam has told of the room so far (nothing until the first answer).
            if (Data(lobby, "kind") == "match" &&
                (Data(lobby, "phase") != "playing" || Data(lobby, "ended") == "1" || !BeatFresh(Data(lobby, "beat")) || !StartedWith(lobby)))
            { ForgetRejoin(); return; }
            if (now < nextRejoinPoll) return;
            nextRejoinPoll = now + RejoinPoll;
            SteamMatchmaking.RequestLobbyData(Id(lobby));
        }

        // ---- Deserters (R533, user 11-10 rule 3; LeavePenalty) ----

        // Counted and enforced in released builds only: the game switches it on (not in the Editor, nor, R1224, in the team's
        // test builds: NetworkRuntime, TestSwitch.InEveryBuild) and keeps the list between
        // runs (PlayerPrefs) through these two.
        public bool LeavePenaltyOn { get; set; }
        public Func<string> LoadLeaves { get; set; }
        public Action<string> SaveLeaves { get; set; }
        List<double> leaves;
        List<double> Leaves => leaves ?? (leaves = LeavePenalty.Decode(LoadLeaves != null ? LoadLeaves() : ""));
        // Desertions that count now, and how long matchmaking is still stopped (0: it is not).
        public int Desertions => LeavePenaltyOn && Online ? LeavePenalty.Count(Leaves, ServerNow()) : 0;
        public double PenaltySeconds => LeavePenaltyOn && Online ? LeavePenalty.SecondsLeft(Leaves, ServerNow()) : 0;
        // Leaving now would be a desertion: a started public match that is not over, this player seated in it, with
        // another player still in it.
        public bool WouldDesert => LeavePenaltyOn && Online && Started && !MatchEnded && resultSeen != Match && !privateRoom &&
                                   Roster.ContainsKey(Self) && Roster.Keys.Any(id => id != Self && !BotIdentity.IsBot(id));
        // This PC saw the match's result (the match's link says so, on every PC): leaving from here on is nobody's
        // desertion, even before the room's own mark (`ended`: only the room's owner can write it, and a host that has
        // just changed writes it late) has arrived. Kept by room, so the next match starts clean.
        ulong resultSeen;
        public void SawResult() { if (Match != 0) resultSeen = Match; }
        // What leaving now would cost, for the in-game menu's warning; "" when it costs nothing.
        public string LeaveWarning
        {
            get
            {
                if (!WouldDesert) return "";
                int count = Desertions + 1;
                double ban = LeavePenalty.BanSeconds(count);
                return ban > 0 ? Loc.F("지금 나가면 24시간 안의 {0}번째 탈주라 매칭이 {1:0}분 동안 정지됩니다.", count, ban / 60)
                               : Loc.F("지금 나가면 탈주 {0}회로 기록됩니다. 24시간 안에 {1}회부터 매칭이 정지됩니다.", count, LeavePenalty.Free + 1);
            }
        }
        // Why this party cannot search now: this player's stop, or a member's (party member data "ban"). Null: it can.
        string PenaltyBlock()
        {
            double left = PenaltySeconds;
            if (left > 0) return Loc.F("탈주 벌칙으로 매칭이 정지되어 있어요. {0} 남음 (24시간 안에 {1}번 나감)", LeavePenalty.Clock(left), Desertions);
            if (Party == 0) return null;
            double now = ServerNow();
            foreach (ulong id in PartyMembers)
            {
                if (id == Self || !double.TryParse(MemberData(Party, id, "ban"), NumberStyles.None, CultureInfo.InvariantCulture, out double until) || until <= now ||
                    until > now + LeavePenalty.Longest + 60) continue;   // R1183: longer than any stop is not one (a member's own word)
                return Loc.F("파티원 {0} 님이 탈주 벌칙으로 매칭 정지 중이에요. {1} 남음", Name(id), LeavePenalty.Clock(until - now));
            }
            return null;
        }
        // The same for the lobby's start button; "" when the party may search.
        public string PenaltyNotice => Online ? PenaltyBlock() ?? "" : "";

        // The player's own choice to leave (the in-game menu's 나가기): a desertion when the match is under way.
        // R1052: a spectator that leaves by choice has stopped watching: the match is not kept for it to come back to
        // (a crash or a closed game keeps it, TrackRejoin), so it does not hold the player out of the next match.
        public void LeaveByChoice()
        {
            bool stopsWatching = Started && !Roster.ContainsKey(Self) && IsSpectator(Self);
            string told = NoteDesertion();
            Cancel();
            if (stopsWatching) ForgetRejoin();
            if (told != null) Error = told;
        }
        // Writes the desertion down, if leaving now is one. What to tell the player, or null.
        string NoteDesertion()
        {
            if (!WouldDesert) return null;
            double now = ServerNow();
            leaves = LeavePenalty.Add(Leaves, now);
            SaveLeaves?.Invoke(LeavePenalty.Encode(leaves));
            int count = LeavePenalty.Count(leaves, now);
            double ban = LeavePenalty.BanSeconds(count);
            Diagnose($"탈주 기록: 24시간 안에 {count}번째" + (ban > 0 ? $", 매칭 정지 {ban / 60:0}분" : ""));
            return ban > 0 ? Loc.F("경기 도중 나가 탈주 {0}회째예요. 매칭이 {1:0}분 동안 정지됩니다.", count, ban / 60)
                           : Loc.F("경기 도중 나가 탈주 {0}회로 기록됐어요. 24시간 안에 {1}회부터 매칭이 정지됩니다.", count, LeavePenalty.Free + 1);
        }
        // Development builds: forget this player's desertions (for testing the rule itself).
        public void ClearLeavePenalty()
        {
            leaves = new List<double>();
            SaveLeaves?.Invoke("");
        }
        // A stop still running, for the party's leader to see (party member data "ban": until when, Steam server time).
        ulong banParty;
        string publishedBan = "";
        void PublishPenalty()
        {
            if (Party == 0) { banParty = 0; return; }
            double until = LeavePenaltyOn ? LeavePenalty.BannedUntil(Leaves) : 0;
            string value = until > ServerNow() ? until.ToString("F0", CultureInfo.InvariantCulture) : "";
            if (Party == banParty && value == publishedBan) return;
            SteamMatchmaking.SetLobbyMemberData(Id(Party), "ban", value);
            banParty = Party; publishedBan = value;
        }
        // The host's race is decided (R125, Pawn Rush): nobody comes back into the room any more (R538: a player
        // who left could until now), and a new host after this one keeps it so (the mark lives in the room's data,
        // rule 15).
        // R504: the end is kept until this host owns the room. A match decided in the moment before Steam handed a new
        // host the room lost it: only the owner can write, this ran once, and once the room was its own the new host
        // opened the finished match's door again (the poll writes the end now, before the seats).
        public void EndMatch()
        {
            if (!Online || Match == 0 || !IsHost || Data(Match, "ended") == "1") return;
            endWanted = true;
            if (Owner(Match) != Self) return;
            WriteEnded();
            PublishSeats();
        }
        void WriteEnded() { if (endWanted && Data(Match, "ended") != "1") Set(Match, "ended", "1"); }
        // 11-11 (the user: an Editor host stopped Play, the room still read "playing" and the lobby still offered to go back):
        // the room's owner stamps the server clock into it every BeatSeconds while the match runs. A room whose stamp is
        // older than BeatStale has nobody running it (an Editor stopped, a crash) and is no match to go back to.
        public const float BeatSeconds = 5f, BeatStale = 20f;
        float nextBeat;
        void Beat(float now)
        {
            if (now < nextBeat || MatchEnded) return;
            nextBeat = now + BeatSeconds;
            Set(Match, "beat", ((long)ServerNow()).ToString(CultureInfo.InvariantCulture));
        }
        static bool BeatFresh(string beat) =>
            long.TryParse(beat, NumberStyles.Integer, CultureInfo.InvariantCulture, out long at) && Math.Abs(ServerNow() - at) <= BeatStale;   // R1183: nor a stamp from the future (it never went stale)
        public bool MatchEnded => Match != 0 && (endWanted || Data(Match, "ended") == "1");

        // R1150: out of a waiting room somebody else hosts only once that host has heard of it (Leaving meanwhile): the room may
        // have started in this very moment, and then the player goes into the match with its party (SteamSession.Leave.cs).
        public void Cancel()
        {
            if (way == Way.Booking) DropBooking();   // R1223: called off on the way into the booked room
            string why = Started ? "경기에서 나감" : Match != 0 ? "대기실에서 나감(취소)" : "매칭 취소";
            if (!AskToLeave(why, null)) Cancel(why);
        }

        // The same, with why for Player.log (R525): a ConnectionStatus or a Status line was all a build kept of it.
        // R1048: from a finished match in a room a player made, back to the room's screen (SteamSession.Again.cs) - the
        // result's 로비로, its countdown, the end card, the menu after the result. The session's own ways out (Quit: Steam
        // gone, the party left, the game closing) leave the room as before.
        public void Cancel(string why)
        {
            if (!Online) return;
            if (GoesBackToRoom) { BackToRoom(why); return; }
            Quit(why);
        }
        void Quit(string why)
        {
            if (!Online) return;
            Diagnose(why);
            Leave();
        }

        void Leave()
        {
            if (!Online) return;
            ForgetLeaving();
            ForgetJoinRefusal();
            NoteMatchingOff();   // (R1197: Player.log)
            // Leaving a started match takes only this player out (R60). Its seat stays
            // its own (R538: it may come back, nobody else may take it), a leaving host
            // hands the match on, and party members still in it play on, whatever the
            // party's route says.
            bool alone = Started;
            generation++; pending = false; Searching = false; joinedByNumber = false; candidates.Clear(); DropJoin();
            way = Way.None; quickMade = 0; quickRooms.Clear();   // R1223
            if (IsLeader) { Set(Party, "route", "idle"); SteamMatchmaking.SetLobbyJoinable(Id(Party), true); }
            else if (Party != 0)
            {
                cancelledFollower = true;
                // Only a search is called off for the whole party. R644 (user 11-14: "그 사람만 나가고, 나머지 파티원과
                // 방은 그대로"): a member that already had its seat in the waiting room leaves it alone - by choice or
                // thrown out (its link dropped) - and its party stays; it used to call the whole party's search off.
                bool seatedWaiting = !alone && Match != 0 && seenRoster;
                leftRoom = seatedWaiting ? Match : 0;
                leftMatch = alone ? Match : 0;
                // R1011 (gap C): a member that could not get in (Fail) marks its "cancel" as such, so its leader does not
                // tell the party that someone cancelled.
                if (!alone && !seatedWaiting) SteamMatchmaking.SetLobbyMemberData(Id(Party), "cancel", (leavingOnError ? FailedMark : "") + Guid.NewGuid().ToString("N"));
                // R1037 (gap M): its leader takes the party to another room by itself (SearchAgain); this member goes
                // along again once the party's route leaves the room it could not get into (PollParty) - the room it is
                // in, or the one the route named when Steam turned it away at the door.
                followFailed = leavingOnError && !alone && !seatedWaiting;
                if (followFailed) { leftRoom = Match != 0 ? Match : ulong.TryParse(Route(Party), out ulong aimed) ? aimed : 0; followFailed = leftRoom != 0; }
            }
            // R1011: a leader calling the matching off takes its whole party out of a waiting room it hosts.
            LeaveMatchInternal(withParty: IsLeader && !alone); Status = Loc.T("파티로 돌아왔습니다.");
            PublishPlaying();
        }
        public void LeaveParty()
        {
            if (!Online) return;
            Quit("파티를 나감"); LeavePartyInternal(); CreateParty();
        }
        void LeavePartyInternal()
        { if (Party != 0) SteamMatchmaking.LeaveLobby(Id(Party)); Party = 0; partyOwner = 0; PartyBots = 0; ForgetRematch(); }
        // R1011: `withParty` - this player goes because its leader took the party on (another room, a new search, the
        // matching called off). A waiting room's host among the members then takes the whole party out of the books, not
        // itself alone, so the room goes to someone who stays: it could go to one of its own party on the way out, and the
        // next host's record seated the party that had left (R1011 load simulation: rosters naming players in two rooms).
        void LeaveMatchInternal(bool withParty = false)
        {
            if (Match != 0)
            {
                if (IsHost)
                {
                    // A live match carries on without us: the fittest player left
                    // takes over. A waiting room goes to its best PC with everyone
                    // else's reservations (R159). A room with nobody else closes.
                    ulong next = 0;
                    List<ulong> ranked = null;
                    bool handed = false;
                    // R1138: a room played in and not open again yet (HeldOut) is handed on like its match: a PC that took
                    // the match over midway never had the seats in its books (they come as the room opens), found nobody to
                    // hand them to and closed the room under everybody.
                    if (Started || (HeldOut && reservations.Groups.Count == 0))
                    {
                        var inRoom = Members(Match);
                        // R533: a manager that hosts names the next manager before the room goes to the next host.
                        LeaveManagerBehind(inRoom);
                        // R1052: not to a player this host's scene link stopped hearing (LivePeerLost) - on 12-09 the match
                        // went to a player who had left 8 s before and was still in this host's Steam list. Nobody heard
                        // at all (this host's own link is down): the best of them, as before, rather than close the room.
                        var others = Candidates(inRoom).Where(c => c.Id != Self).ToList();
                        ranked = RankNow(Heard(others));
                        if (ranked.Count == 0) ranked = RankNow(others);
                        if (ranked.Count > 0) next = ranked[0];
                    }
                    else if (Owner(Match) == Self)
                    {
                        // R295: a room handed to us and left before we read its
                        // reservations: they are only in the room's record so far. R689: with the seats held as above.
                        if (adoptReservations) { LoadReservations(); adoptReservations = false; HoldAdoptedSeats(Time.realtimeSinceStartup); }
                        // A party's leader takes the party along (its members follow it out). R644: anyone else
                        // goes alone - a party member that hosts leaves its party seated.
                        var mine = reservations.Find(Self);
                        if (mine != null) { if (mine.Leader == Self) reservations.Remove(mine.Leader); else reservations.RemoveMember(Self); }
                        if (withParty && Party != 0)
                            foreach (ulong id in Members(Party)) { var theirs = reservations.Find(id); if (theirs != null) reservations.Remove(theirs.Leader); }
                        // R695: or its spectator's seat.
                        if (spectators.Remove(Self)) { spectatorSince.Remove(Self); PublishSpectators(); }
                        var present = PresentNow();
                        PublishRoster();
                        LeaveManagerBehind(present);
                        // R644: to the best machine of those seated, whatever it measures. It used to be weighed
                        // against this leaving host as an unknown machine (300 points), and a room of PCs that all
                        // measured less was closed instead of handed on.
                        var heirs = HostElection.RankAlone(Candidates(present).Where(c => c.Id != Self && Seated(c.Id, present)));
                        if (heirs.Count > 0) { HandOffWaiting(heirs[0], "", notify: false, leaving: true); handed = true; }
                    }
                    // R644: a waiting-room host that does not own the room (the role has just come to it) has nothing
                    // to hand over: the others see it gone and the next in line steps in (FollowWaitingHost).
                    else handed = true;
                    if (next != 0) HandOff(next, ranked, "", notify: false);
                    else if (!handed) { Set(Match, "phase", "closed"); Set(Match, "open", "0"); SteamMatchmaking.SetLobbyJoinable(Id(Match), false); }
                }
                SteamMatchmaking.LeaveLobby(Id(Match));
            }
            Match = Host = 0; Started = admitted = seenRoster = false; invalidHostSince = -1; Roster.Clear(); reservations.Clear();
            rejoining = false;
            playedIn = roundRoom = backRoom = 0; wentBack = false;
            resultSeen = 0;   // R1134: the room may be come back to for its next match
            loadPercent = 0; publishedLoad = -1; readySince = -1;
            ResetHostState();
            SessionChanged?.Invoke();
        }
        void Fail(string error) { Diagnose("나감: " + error); leavingOnError = true; try { Leave(); } finally { leavingOnError = false; } Error = error; Status = error; }
        // R1011: Leave on the way out of Fail, and the mark a member's "cancel" then starts with.
        bool leavingOnError;
        const string FailedMark = "fail:";
        // R1037 (gap M of the 12-09 matchmaking load simulation: "매칭이 저절로 멈춤" 3 ~ 14 times a 6,000-player run): a
        // party in random matching whose member could not get into the room (Steam kept turning it away, its seat request
        // timed out), or whose seats were let go, used to stop matching with a line on screen
        // ("파티원이 경기에 들어가지 못해 매칭을 멈췄습니다.", "예약이 해제되었거나 파티원 연결이 끊겼습니다.") and the players
        // had to press 매칭 again. The leader now takes the party out of that room and searches again a moment later -
        // same mode, same size - up to AutoRetries times a press (FindMatch); after that it stops with the line as
        // before. A member that really cancels still stops the party's matching at once. Nothing new is written to a
        // room or read from one: a member that failed follows its party again by the route it already reads.
        public const int AutoRetries = 3;
        int autoRetries;
        bool followFailed;
        bool SearchAgain(string why, string status)
        {
            float now = Time.realtimeSinceStartup;
            int most = LimitMet ? 3 * AutoRetries : AutoRetries;   // (R1197, SteamSession.Answers.cs)
            if (!IsLeader || !Searching || Started || privateRoom || joinedByNumber || Party == 0 || autoRetries >= most) return false;
            autoRetries++;
            if (Match != 0) avoidRooms[Match] = now + AvoidRoomFor;
            Diagnose($"{why}: 방에서 나와 다시 찾음({autoRetries}/{most})");
            generation++; pending = false; candidates.Clear(); emptySearches = 0; DropJoin();
            LeaveMatchInternal(withParty: true); Set(Party, "route", "search");
            Error = ""; Status = status; nextSearch = now + UnityEngine.Random.Range(2f, 4f);
            return true;
        }
        // For the scene flow: leave the match and tell the player why.
        public void Abort(string reason) { if (Online) Fail(reason); }

        // R525 (user 11-09, the first public test with six PCs: "매칭 중에 호스트PC가 10초 시점에서 계속 튕기는 현상 ... 제일
        // 시급"): every way out of a room, every change of its host and every wait for its owner goes to Player.log, with the
        // room as this PC sees it. Before, a player thrown out left no line anywhere (Fail only set the HUD's text), so the
        // builds' logs could not say which rule had done it. Rare lines (state changes only), never per frame.
        void Diagnose(string what)
        {
            string room = Match == 0 ? "방 없음"
                : $"방 {Match} · {Data(Match, "phase")} · 물리 담당 {Who(Host)} · 주인 {Who(Owner(Match))} · 기록 {Who(ParseId(Data(Match, "host")))}" +
                  $" · 방장 {Who(ParseId(Data(Match, "manager")))} · {(IsHost ? "내가 물리 담당" : "참가자")} · 명단 {Roster.Count}{(Roster.ContainsKey(Self) ? "(나 있음)" : "(나 없음)")}" +
                  $" · 방 인원 {Members(Match).Count}{(Started ? " · 경기 중" : "")}";
            string party = Party == 0 ? "" : IsLeader ? " · 파티장" : " · 파티원";
            Debug.Log($"[ChessFight] 세션: {what} | {room}{party} | t {Time.realtimeSinceStartup:0.0}");
        }

        string Who(ulong id) => id == 0 ? "-" : id == Self ? "나" : LogName(id);

        // Tells the party which started match we are playing ("match"), so a leader
        // back in the lobby does not queue us again meanwhile (PartyStillPlaying).
        void PublishPlaying()
        {
            if (Party == 0) return;
            string value = Started ? Match.ToString() : "";
            if (Party == playingParty && value == publishedPlaying) return;
            SteamMatchmaking.SetLobbyMemberData(Id(Party), "match", value);
            playingParty = Party; publishedPlaying = value;
        }

        // Steam friends see "Join game" on us while our party can take them.
        // A search locks the party lobby, so the offer is withdrawn meanwhile.
        void UpdatePresence()
        {
            string connect = Party != 0 && !Busy ? "+connect_lobby " + Party : "";
            // Friends see this under our name in the lobby's friend panel.
            string mode = (MatchMode ?? PartyMode).Name;
            string status = Match != 0 ? mode + (Started ? " 경기 중" : " 매칭 중") : Busy ? mode + " 매칭 찾는 중" : $"로비에서 대기 중 · 파티 {PartyMembers.Length}/6";
            string next = connect + "|" + status;
            if (next == presence) return;
            presence = next;
            // An empty value removes the key.
            SteamFriends.SetRichPresence("connect", connect);
            SteamFriends.SetRichPresence("status", status);
        }
        public void Dispose()
        {
            if (disposed) return;
            // R533: closing the game in the middle of a match is a desertion like the menu's 나가기.
            if (Online) { NoteDesertion(); Quit("게임 종료"); LeaveYardForGood(); LeavePartyInternal(); SteamFriends.ClearRichPresence(); }
            disposed = true;
            foreach (var c in callbacks) c.Dispose(); foreach (var c in calls) c.Dispose();
            callbacks.Clear(); calls.Clear();
            if (Online) SteamAPI.Shutdown(); Online = false;
        }
    }
}
