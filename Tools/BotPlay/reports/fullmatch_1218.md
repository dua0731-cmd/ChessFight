# Whole Pawn Rush matches with the way planner, and a build for JY to play one (2026-12-18, night)

JY, 12-18 ~02:35: "내가 확인하게 빌드도 올려줘. 이번엔 그러면 아예 폰러쉬 인게임 환경처럼 맵 랜덤하게 생성되고, 내가 끝까지
해볼 수 있었으면 좋겠어". Measured in silent bot-only matches (try_full.sh, simulated time) and two real-time checks with a
scripted seat; not verified - JY has not played it yet.

## What a whole match needed (bot files only)

| change | why (run) |
|---|---|
| every section's way maps made at the race start (-botWayPrebuild; on by itself in real time) | a map takes 0.1 - 4.6 s; in real time the game would stop each time the first bot came to a section. Start-up now stops 5.7 - 8.8 s, once |
| the maps tick 30 times a second in real time | 6 ms a tick; an uncapped frame rate would pay it every frame |
| real time keeps the game's own v-sync and frame limit | the bot runs' uncapped frames are for simulated speed, not for a person |
| mini-game sections, the corridor into them and the way out of them: the route's rules, not the eyes | f1: every bot stood at the entry of the moat drawbridge's and the front plaza's games until its rescue (the way map has no way to the stations) |
| a game completed without being played (the stand-in, or the late gate) is finished as a remote PC shows it: the drawbridge down (MiniGameBase.ApplyRemote), the plank bridge's slots laid and shown | f2-f4: 46 falls a team at the drawbridge and 55 at the east wing's planks after the stand-in; a person's seat, which has no rescue, would have been stuck there for good |
| map size cap 90000 -> 250000 nodes | the royal library's map was cut short |
| a race section whose map knows no way across: the route's rules | the royal library (below) |

## Results (2 games a run, 12 bots, practised, 6 sections drawn from the seed)

- Seed 1000 (garden, moat drawbridge, stair hall, grand ballroom, observatory, throne hall E), f4: the crown at 596 s, no
  rescue at all.
- Seeds 2000 / 3000 (front plaza or drawbridge, stair hall, east wing or king's bedroom, royal library, throne hall E), f5:
  the crown at 769 s and 762 s; every mini-game finished and crossed with no fall. The royal library is not crossable by
  the bots yet: its books, stamps, typewriter door and giant chess are not seen by the eyes. With the route's rules
  (f5) they fall 126 - 127 times a game and are rescued 32 times (12 fall_loop at CP401, 20 no_progress at CP403 - 404),
  CP400 to CP500 in 300 - 312 s; with the eyes (f4/i1, the same seed 2000) they stood at each of its six checkpoints until
  a rescue (42), 379 s from the section's entry to CP500, about a minute slower. f5's way is kept.
- The one error in these logs is the game's: the stair hall's carpet texture does not load in a windowless run (the file
  is there; JY's windowed games never logged it).
- Real time (rt1, rt2, scripted seat, headless): the game keeps real time (a record line every 0.050 s; the longest gaps
  0.13 - 0.38 s).

## For JY

Build C:/cf-gfx/botplay/build_play1 (sound on, 12-18 03:11, main e3d05c93) with the bot DLL of this commit swapped in.
One command (a new course each start; 10 matches one after another; Alt+F4 closes and keeps the record):

    & "C:\cf-gfx\botplay\build_play1\ChessFightBots.exe" -botMatch pawnrush -botSeat W1 -botSound -botHuman start -botPeople practised -botPeopleFile C:\Users\trews\OneDrive\Desktop\chess5555\ChessFight\RigWork\ai-bot-test\tree\Tools\BotPlay\people_fit.txt -botGait -botGaitFile C:\Users\trews\OneDrive\Desktop\chess5555\ChessFight\RigWork\ai-bot-test\tree\Tools\BotPlay\gait_fit.txt -botEyes -botWay -botTeamSize 6 -botSeed (Get-Random -Maximum 1000000) -botMatches 10 -botOut C:\cf-gfx\botplay\runs\jy_full -logFile C:\cf-gfx\botplay\runs\jy_full.log -screen-fullscreen 0 -screen-width 1600 -screen-height 900

What differs from a real match: the bots cannot play mini-games (a team's game finishes itself 60 s after its first pawn
reaches the station); a bot that makes no progress for 60 s, or falls again and again, is moved to the next checkpoint
(the person never is); the race start stops for 5 - 9 s while the bots read the course.

## Open

- The royal library (books, stamps, typewriter door, giant chess) - needs the eyes to know them.
- Sections never run whole with the way planner: war room, vault, laundry and the others not drawn in these seeds.
- The banquet hall's ropes (moves_1218.md).
