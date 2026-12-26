# R1123 Royal jewel workshop sounds

User 12-26: "1. 흔들 체 2.  3. 이런식으로 글 안내 표지 붙어 있는 것 순으로 할거야 1번부터 시작하자" (the list:
Docs/PawnRush/PAWN_RUSH_ROYAL_JEWEL_WORKSHOP_SFX.md; the way: the royal clock tower's, R1098). Sign by sign.

ElevenLabs flow "R1123 왕실 세공실 소리" (`RoM71rOOpa0ZB5b6jGZ1`), model `eleven_text_to_sound_v3`, 4 takes a prompt, prompt_influence
0.3 and the model's own length unless the table says otherwise. Takes: `raw/<kind>_<n>.mp3` (not in git; `sessions.txt` has the run's
session ids). `bake.py` picks by the numbers, or what `picks.json` names (`{"sieve_turn": 3}`; of a kind with several clips the
second is `sieve_jerk1`, the third `sieve_jerk2`), and writes `Assets/Resources/RoyalJewelWorkshopSfx/<File>.wav`; every take trimmed the same way
goes to `takes/` for listening. After a new pick copy bake.py's `vol` (and a jerk's `lead`) into RoyalJewelWorkshopSound.cs.
**Not heard by the user yet; picked by the numbers.**

## Sign 1, the swinging sieves (12-26)

| kind | list | file | picked | game length (s) | volume in code | when | prompt |
|---|---|---|---|---|---|---|---|
| sieve_turn | B3 | `JwSieveTurn` | 2 | 0.77 | 0.718 | cycle 3 s: 1.05 (0.45 s before a turn), the nearest sieve, 2 - 14 m | One short low creaking groan of thick iron chain straining under a heavy load, then silence, close-mic, dry, no music, no voice (1 s, influence 0.5) |
| sieve_jerk | C1 | `JwSieveJerk0` · `JwSieveJerk1` · `JwSieveJerk2` | 3 · 1 · 4 | 0.32 · 0.39 · 0.38 | 1.0 · 1.0 · 0.946 | its loudest point at 1.5 of 3 s, the three nearest sieves with a take each (1 / 0.4 / 0.4), 2 - 16 m | Heavy iron chains yanked taut once, a loud clank at the very start then a short rattle of loose stones dying away, close-mic, dry, no music, no voice (1.2 s, influence 0.5) |
| sieve_land | C2 | `JwSieveLand0` · `JwSieveLand1` · `JwSieveLand2` | 1 · 4 · 3 | 0.83 · 0.91 · 0.66 | 1.0 · 0.781 · 0.833 | JewelSieveGems.CameDown, louder the harder (0.45 - 1), 2 - 18 m | A weight dropping onto a hanging wire mesh tray: chains clank taut at once, then loose pebbles jump and patter back down on the mesh, close-mic, dry, short, no music, no voice |
| sieve_off | C3 | `JwSieveOff` | 4 | 0.65 | 0.536 | JewelSieveGems.WentOff, 2 - 12 m | Iron chains going slack as a weight leaves a hanging metal tray, one soft loose jingle of chain links, close-mic, dry, very short, no music, no voice |
| gem_kick | C5 | `JwGemKick0` · `JwGemKick1` · `JwGemKick2` · `JwGemKick3` | 2 · 1 · 3 · 4 | 0.40 · 0.41 · 0.41 · 0.40 | 0.931 · 1.0 · 0.942 · 0.648 | JewelSieveGems.Kicked, at most three a second, 1 - 7 m | A small pebble flicked against a metal wire rack, one loud clear hard tick then two tiny bounces, close-mic, dry, no music, no voice (1 s, influence 0.5) |
| gem_roll | C4 | `JwGemRoll` | 1 | 5.00 | 0.651 | loop at the nearest sieve, 0.2 - 1 with the swing's speed, 1 - 9 m | Many small rough gemstones rolling slowly back and forth on a taut wire mesh sieve, soft continuous stony rolling, steady, close-mic, dry, seamless loop, no music, no voice (5 s, loop, influence 0.45) |
| sift_dust | C6 | `JwSiftDust` | 2 | 5.00 | 0.198 | loop under the nearest sieve, 0.6 - 1, most right after a turn, 1 - 7 m | Fine mineral dust and tiny grains sifting continuously through a wire mesh, very soft dry sandy hiss, steady, close-mic, dry, seamless loop, no music, no voice (5 s, loop, influence 0.45) |
| sieve_shaft | C7 | `JwSieveShaft` | 4 | 6.00 | 0.249 | loop on the shaft (y 9.8) nearest the ear, 3 - 18 m | A long heavy iron shaft turning slowly in old bearings overhead, low steady metal creaking and a soft deep rumble, no ticking, seamless loop, no music, no voice (6 s, loop, influence 0.45) |
| mesh_land | A4 | `JwMeshLand0` · `JwMeshLand1` · `JwMeshLand2` | 1 · 2 · 4 | 0.57 · 0.46 · 0.57 | 1.0 · 0.883 · 0.832 | CourseSurfaceSound.land on `JW sieve bed` | A small wooden figure landing on a taut wire mesh grate, one springy metallic thud, close-mic, dry, short, no music, no voice |
| marble_land | A1 | `JwMarbleLand0` · `JwMarbleLand1` · `JwMarbleLand2` | 2 · 4 · 1 | 0.29 · 0.26 · 0.27 | 0.72 · 0.79 · 0.802 | CourseSurfaceSound.land on the yard, the entry apron, the polishing loft, the north shelf | A small wooden figure landing on both feet on a polished marble floor, one hard clean knock, close-mic, dry, short, no music, no voice |
| pit_poof | D3 | `JwPitPoof0` · `JwPitPoof1` | 1 · 4 | 0.39 · 0.35 | 1.0 · 0.975 | KillVolume.Entered of `JW dust pit 1 / 2 (dead zone)`, 3 - 24 m | A body falling into a deep heap of fine powder, one soft heavy muffled whump, then a few small pebbles trickling down, close-mic, dry, short, no music, no voice |
| mesh_walk | A4 | `JwMeshStep0` - `5` | six steps cut from the takes | 0.10 - 0.22 | 0.5 (each -20 dB, 50 ms) | CourseSurfaceSound.step on `JW sieve bed` | Slow separate footsteps of a small wooden figure on a taut wire mesh grate, each step one crisp springy metal tap with a short gap of silence between, close-mic, dry, no music, no voice (4 s, influence 0.5) |
| marble_walk | A1 | `JwMarbleStep0` - `5` | six steps cut from the takes | 0.17 - 0.22 | 0.5 (each about -20 dB, 50 ms) | CourseSurfaceSound.step on the marble floors | Slow separate footsteps of a small wooden figure on polished marble slabs, each step one hard clean tap with a short gap of silence between, faint large hall, no music, no voice (4 s, influence 0.5) |

`first_sieve_turn` · `first_sieve_jerk` · `first_gem_kick`: the first prompts' takes, not used - the turns and jerks began late and long,
three of the four kicks were almost silent.

## Sign 1, the claws that pick players (12-26, code: RoyalJewelWorkshopSound.Claws.cs)

| kind | list | file | picked | game length (s) | volume in code | when | prompt |
|---|---|---|---|---|---|---|---|
| claw_wake | B1 | `JwClawWake` | 4 | 0.47 | 1.0 | the state turns to Track (1.5 s rest), at the trolley, 3 - 22 m | One single loud heavy iron gear clunk, like a big lever engaging, followed by two chain links settling and then silence, close-mic, dry, no music, no voice (1.2 s, influence 0.5) |
| claw_lock | B2 | `JwClawLock` | 1 | 0.63 | 0.878 | the state turns to Lock, 1.05 s before the jaws, 3 - 26 m | A crane brake biting: a very short harsh metal screech immediately stopped by one loud heavy iron latch clack, then silence, close-mic, dry, no music, no voice (1 s, influence 0.5) |
| claw_run | C8 | `JwClawRun` | 3 | 5.00 | 0.444 | loop on each claw's trolley, by its speed (pitch 0.85 - 1.25), 3 - 20 m | Heavy iron crane wheels rolling along an overhead steel rail, steady low metallic rumble with a fine grinding edge, no clanks, seamless loop, close-mic, dry, no music, no voice (5 s, influence 0.45, loop) |
| claw_brake | C9 | `JwClawBrake` | 1 | 0.35 | 0.873 | the trolley over 2.6 m/s drops under 45 % of it while it follows (0.9 s rest), 3 - 18 m | One very short squeal of an iron wheel braking on a steel rail, a quick sharp skid at the very start, then silence, close-mic, dry, no music, no voice (1 s, influence 0.5) |
| claw_drop | C10 | `JwClawDrop` | 3 | 0.36 | 1.0 | the state turns to Drop, half way down, 3 - 26 m (0.36 s of the take, made to grow) | A heavy chain let loose and running out fast through an iron pulley, one quick rushing metallic rattle that starts at once and gets louder, close-mic, dry, no music, no voice (1 s, influence 0.5) |
| claw_shut | C11 | `JwClawShut` | 3 | 0.44 | 1.0 | its loudest point 0.13 s into Shut, as the jaws meet, 3 - 34 m | Three heavy iron claws snapping shut together, one massive loud metal clang at the very start with a deep thud, a little stone grit scattering after, close-mic, dry, no music, no voice (1.2 s, influence 0.5) |
| claw_grab | C12 | `JwClawGrab` | 4 | 0.20 | 1.0 | Held in the claw's state turns true (a client: as the packet comes), 3 - 26 m | A solid wooden toy clamped hard between iron jaws, one loud hollow wooden knock at the very start then a tiny squeeze creak of wood, close-mic, dry, no music, no voice (1 s, influence 0.5) |
| claw_lift | C13 | `JwClawLift` | 4 | 4.00 | 0.723 | loop at the trolley by how fast the chain winds; pitch 0.88 and full with somebody, 1.05 and 0.75 without, 3 - 20 m | A heavy iron chain being wound up on a winch, steady fast ratcheting chain links clicking over a drum, constant speed, seamless loop, close-mic, dry, no music, no voice (4 s, influence 0.45, loop) |
| claw_sway | C14 | `JwClawSway0` · `JwClawSway1` | 2 · 3 | 0.15 · 0.28 | 0.41 · 0.547 | the hub swings over 0.075 rad off the plumb (1.3 s rest), 2 - 12 m | Thick iron chain links knocking together, one loud clear clink at the very start then two smaller clinks fading out, close-mic, dry, no music, no voice (1.2 s, influence 0.5) |
| claw_let | C15 | `JwClawLet` | 4 | 0.13 | 0.854 | the state turns to Let, 3 - 24 m | Iron claws springing open, one loud mechanical release clack at the very start, then a few small stone crumbs dropping off, close-mic, dry, no music, no voice (1 s, influence 0.5) |
| pit_thud | C16 | `JwPitThud` | 2 | 0.60 | 0.485 | KillVolume.Entered of a dust pit within 2.5 s of a claw letting go there, in place of D3, 4 - 24 m | A body landing far below in a deep pit of fine powder, one low muffled distant thud at the very start with a soft puff of dust, faint stone echo, no music, no voice (1.2 s, influence 0.5) |

`first_claw_wake` · `first_claw_sway`: the first prompts' takes, not used - the wake rattled on evenly with no first clunk, three of the
four sways were almost silent.

## Sign 2, riding a light (12-26, code: RoyalJewelWorkshopSound.Light.cs)

| kind | list | file | picked | game length (s) | volume in code | when | prompt |
|---|---|---|---|---|---|---|---|
| light_in | C17 | `JwLightIn` | 4 | 0.98 | 0.471 | a pawn begins to be carried along a light, at the pawn, 2 - 22 m | A small futuristic hover ship lifting off, a clear mid-range humming synth engine tone rising smoothly in pitch with an airy whoosh, starts at once, bright enough for small speakers, no deep bass rumble, no music, no voice (1.5 s, influence 0.5) |
| light_ride | C18 | `JwLightRide` | 2 | 4.00 | 0.498 | loop on each rider (six voices), by its speed: 12 m/s pitch 1, 18 m/s 1.18, 2 - 18 m | Inside a small sleek spaceship gliding smoothly at speed, steady warm anti-gravity engine hum with a soft airy whoosh around it, constant speed, smooth and pleasant, seamless loop, no beeps, no music, no voice (4 s, influence 0.45, loop) |
| mirror_bend | C19 | `JwMirrorBend` | 4 | 0.32 | 1.0 | a rider passes the bend of light 2 or 3, at the mirror, 3 - 24 m | One bright clear ping of a thick mirror glass struck once at the very start, ringing briefly, with a few thin chain links trembling after it, close-mic, dry, no music, no voice (1.2 s, influence 0.5) |
| light_out | C20 | `JwLightOut` | 2 | 0.98 | 0.445 | a rider reaches the hoop or the frame, there, 2 - 20 m | A small sleek spaceship's anti-gravity drive powering down and settling, a warm hum loud at the very start gliding smoothly downward and fading into a soft puff of air, no music, no voice (1.5 s, influence 0.5) |
| light_fall | C21 | `JwLightFall` | 1 | 0.44 | 0.604 | a rider leaves the light on its way, at the pawn, 2 - 20 m | A small futuristic hover ship engine suddenly losing power, loud at the very start, the warm mid-range hum dropping quickly in pitch and cutting out with a soft puff of air, then silence, no explosion, no deep bass rumble, no music, no voice (1 s, influence 0.5) |
| rider_bump | C22 | `JwRiderBump` | 4 | 0.18 | 1.0 | LightRides.Met (bump) where it is judged; elsewhere from how near two riders are, 2 - 20 m | Two small solid wooden toy figures knocking together once, one round hollow wooden clonk at the very start with a faint shiver of crystal glass after it, close-mic, dry, no music, no voice (1 s, influence 0.5) |
| rider_shove | C23 | `JwRiderShove` | 2 | 0.13 | 0.813 | LightRides.Met (shove) where it is judged; elsewhere from how fast a rider is thrown aside, 2 - 22 m | A very quick short swish of air immediately followed by one hard thump against a solid wooden toy body, a strong shove, then silence, close-mic, dry, no music, no voice (1 s, influence 0.5) |

The first ride (12-26) was a crystal glass; the user did not like it ("약간 우주선 타는 듯한 느낌의 빛타는 느낌으로 시안 3개 줘봐") and picked
draft 1 of three, a quiet hovering ship ("시안 1로"): light_in, light_ride and light_out are that draft's takes (picks.json), cut and
coloured as it was heard (bake.py SHIP). light_fall was made to match it afterwards, picked by the numbers. The glass takes stay in
raw/glass_light_*. light_in's takes 1 - 3 had another prompt: "A small sleek spaceship powering up its anti-gravity drive and lifting off,
a soft deep hum that swells quickly and glides upward into a smooth clean whoosh, starts at once, warm futuristic, no music, no voice";
light_ride's takes 4 - 7 as well: "Constant steady hover ship engine tone, a clear mid-range futuristic hum with smooth airy rushing wind,
exactly the same volume and pitch from start to end, no swell, no fade, no pass-by, no deep bass rumble, seamless loop, no music, no voice"
(influence 0.6). The other two drafts, not used: a shimmering UFO beam, a warp tunnel.

The brass where one steps in (A6) is the clock tower's `CtBrassStep` / `CtBrassLand`: no take of its own.

Run: `uv run --no-project --python <a uv Python 3.12+> --with miniaudio --with numpy python -I bake.py <this folder> <project root>`,
or only some kinds with a third argument, e.g. `claw_,pit_thud`
(on this PC give `C:/Users/Makebot2/AppData/Roaming/uv/python/cpython-3.13.18-windows-x86_64-none/python.exe`).
