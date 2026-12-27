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

## 12-27: "나머지 번호 작업하자"

**All of these were picked by the numbers (or by reading their bands: picks.json); nobody has heard them yet.** Influence as given.

### Sign 2 again: heard for as long as one rides (12-27, user: "빛 타는 사운드가 처음만 슝 나고 안나 탈 때 계속 나야 하는데")

| kind | list | file | picked | game length (s) | volume in code | when | length / influence: prompt |
|---|---|---|---|---|---|---|---|
| light_wind | C18 | `JwLightWind` | 3 | 6.0 | 0.789 | all along a ride, with JwLightRide, 9 - 24 m | 6 s / 0.55: Riding inside a sleek hover ship at constant speed: a continuous bright airy rush of wind streaming past over a smooth mid-range anti-gravity engine hum, exactly the same loudness from start to end, no swell, no pass-by, no deep bass rumble, seamless loop, no beeps, no music, no voice |

### Sign 3, the stone-saw carts

| kind | list | file | picked | game length (s) | volume in code | when | length / influence: prompt |
|---|---|---|---|---|---|---|---|
| grit_walk | A2 | `JwGritStep0..` | cut from all |  |  | the cutting loft underfoot | 4 s / 0.5: Slow separate footsteps of a small wooden figure on a marble floor covered with coarse stone dust and grit, each step one hard tap with a crisp gritty crunch, a short gap of silence between, close-mic, dry, no music, no voice |
| grit_land | A2 | `JwGritLand0` | 3 | 0.254 | 1.0 | landing there | 1 s / 0.5: A small wooden figure landing on both feet on a marble floor covered with stone dust, one hard knock with a gritty crunch at the very start, then silence, close-mic, dry, short, no music, no voice |
| cart_warn | B4 | `JwCartWarn` | 4 | 0.63 | 0.977 | the chain snaps taut .55 s before it is pulled back, 3 - 24 m | 1 s / 0.5: A heavy iron mine cart jolting as its pull chain snaps taut, one loud metal clunk and chain snap at the very start, then a very short iron shudder, then silence, close-mic, dry, no music, no voice |
| cart_roll | C24 | `JwCartRoll` | 4 | 5.0 | 0.64 | by its speed, a loop a cart, 3 - 22 m | 5 s / 0.45: A heavy iron cart carrying a huge stone block rolling steadily on steel rails, continuous low rumbling iron wheels with a little chain creak, constant speed, no clanks, seamless loop, close-mic, dry, no music, no voice |
| rail_joint | C25 | `JwRailJoint0` | 2 | 0.411 | 0.889 | over a joint, 2 - 12 m | 0.8 s / 0.5: One heavy iron cart wheel knocking over a single rail joint, one short loud double clack at the very start, then silence, close-mic, dry, no music, no voice |
| saw_spin | C26 | `JwSawSpin` | 2 | 0.656 | 0.662 | .5 s before the cut, 3 - 24 m | 1 s / 0.5: A large circular stone saw blade starting to spin, a quick rising metallic whirr that begins at once and speeds up to full speed, no cutting yet, close-mic, dry, no music, no voice |
| saw_cut | C27 | `JwSawCut` | 2 | 2.0 | 0.483 | the 2 s it stands at the saw, 3 - 28 m | 3 s / 0.5: A big circular saw cutting steadily through a block of raw stone with water spraying on the blade, continuous grinding stone cut with a wet hiss, not shrill, constant loudness, close-mic, dry, no music, no voice |
| saw_down | C28 | `JwSawDown` | 2 | 1.197 | 0.241 | as it leaves, 3 - 18 m | 1.3 s / 0.5: A large circular saw blade winding down after a cut, a whirr loud at the very start quickly falling in pitch and fading out, with two or three water drips at the end, close-mic, dry, no music, no voice |
| cart_stop | C29 | `JwCartStop` | 4 | 0.688 | 0.858 | at the lip, 3 - 24 m | 1 s / 0.5: A heavy iron cart with a hanging stone block stopping hard against a buffer, one loud deep iron thud at the very start, then the chains swing once and settle, close-mic, dry, no music, no voice |
| cart_hit | C30 | `JwCartHit` | 2 | 0.224 | 1.0 | CourseHitSound 100, 3 - 28 m | 1 s / 0.5: A heavy rolling stone block slamming into a solid wooden toy, one massive loud stone thump with a hard wooden crack at the very start, then silence, close-mic, dry, no music, no voice |

### Sign 4, the polishing arms

| kind | list | file | picked | game length (s) | volume in code | when | length / influence: prompt |
|---|---|---|---|---|---|---|---|
| arm_swing | C31 | `JwArmSwing` | 5 | 0.972 | 0.489 | through the light every 2 s, 3 - 22 m | takes 5 - 8 (used): 1.5 s / 0.5: A big padded pendulum swinging past the ear once, one loud breathy airy whoosh of displaced air, swells and fades, mid-range wind sound, no deep bass, no rumble, no impact, close-mic, dry, no music, no voice — takes 1 - 4 (too faint or too deep): 1.5 s / 0.5: A huge heavy soft felt polishing pad on a long iron arm swinging past once, one deep slow whoosh that swells to its loudest in the middle and fades away, no impact, close-mic, dry, no music, no voice |
| arm_turn | C32 | `JwArmTurn` | 7 | 0.64 | 0.254 | where it turns, 2 - 14 m | takes 5 - 8 (used): 1 s / 0.5: Rusty iron hinge creak, one loud short metal squeak of a heavy swinging crane arm at the very start, then silence, close-mic, dry, no music, no voice — takes 1 - 4 (too faint or too deep): 1 s / 0.5: A heavy iron pendulum arm reaching the end of its swing, one short low creak of its axle at the very start with a few wet droplets flicking off, then silence, close-mic, dry, no music, no voice |
| arm_hit | C33 | `JwArmHit` | 1 | 0.157 | 0.993 | CourseHitSound 101, 3 - 28 m | 1 s / 0.5: A big wet padded felt block slamming into a solid wooden toy, one loud heavy soft thump with a dull wooden knock at the very start, then silence, close-mic, dry, no music, no voice |

### Sign 5, the grindstones

| kind | list | file | picked | game length (s) | volume in code | when | length / influence: prompt |
|---|---|---|---|---|---|---|---|
| wet_walk | A3 | `JwWetStep0..` | cut from all |  |  | the wet loft and the steps between the stones | 4 s / 0.5: Slow separate footsteps of a small wooden figure on a wet marble floor, each step one dull tap with a tiny thin water smack, a short gap of silence between, close-mic, dry, no music, no voice |
| wet_land | A3 | `JwWetLand0` | 1 | 0.379 | 1.0 | landing there | 1 s / 0.5: A small wooden figure landing on both feet on a wet marble floor, one solid knock with a short thin splash at the very start, then silence, close-mic, dry, short, no music, no voice |
| wheel_walk | A5 | `JwWheelStep0..` | cut from all |  |  | on a stone | 4 s / 0.5: Slow separate footsteps of a small wooden figure on a rough wet sandstone grindstone, each step one coarse scraping scuff with a low stony thud, a short gap of silence between, close-mic, dry, no music, no voice |
| wheel_land | A5 | `JwWheelLand0` | 3 | 0.306 | 0.916 | landing on one | 1 s / 0.5: A small wooden figure landing on both feet on a big rough wet grindstone, one coarse stony thud with a short scrape at the very start, then silence, close-mic, dry, no music, no voice |
| wheel_turn | C35 | `JwWheelTurn` | 2 | 6.0 | 0.444 | the nearest three stones, 9 - 20 m | 6 s / 0.45: A huge stone grinding wheel turning slowly half sunk in a water trough, steady low stony rumble with water being dragged up and running off, constant, no clanks, seamless loop, close-mic, dry, no music, no voice |
| belt_run | C36 | `JwBeltRun` | 3 | 4.0 | 0.444 | the nearest two belts, 9 - 18 m | 4 s / 0.45: A long leather drive belt running steadily over a wooden pulley, soft continuous leather flapping and light rubbing, constant speed, seamless loop, close-mic, dry, no squeal, no music, no voice |
| wheel_carry | C37 | `JwWheelCarry` | 1 | 4.0 | 1.0 | under feet on a stone that runs against them, 9 - 20 m | 4 s / 0.45: Wooden feet sliding backwards on a rough wet turning stone, continuous coarse gritty scraping, steady, seamless loop, close-mic, dry, no music, no voice |
| trough_splash | D2 | `JwTroughSplash0` | 3 | 0.849 | 1.0 | a fall into a trough, 3 - 24 m | 1.2 s / 0.5: A body falling into a shallow stone trough of murky water, one loud dull splash at the very start, then water slapping the stone sides briefly, close-mic, dry, no music, no voice |

### Signs 6 and 7, the prisms' frames and the crown stand

| kind | list | file | picked | game length (s) | volume in code | when | length / influence: prompt |
|---|---|---|---|---|---|---|---|
| carpet_walk | A7 | `JwCarpetStep0..` | cut from all |  |  | the crown stand | 4 s / 0.5: Slow separate footsteps of a small wooden figure on a very thick velvet carpet, each step one soft muffled padded thump, a short gap of silence between, no echo, close-mic, dry, no music, no voice |
| carpet_land | A7 | `JwCarpetLand0` | 2 | 0.252 | 0.709 | landing there | 1 s / 0.5: A small wooden figure landing on both feet on a very thick velvet carpet, one soft muffled padded thump at the very start, then silence, no echo, close-mic, dry, no music, no voice |
| frame_walk | A8 | `JwFrameStep0..` | cut from all |  |  | all six frames alike | 4 s / 0.5: Slow separate footsteps of a small wooden figure on a marble slab held in a hanging brass frame, each step one hollow stone tap with a faint metal resonance, a short gap of silence between, close-mic, dry, no music, no voice |
| frame_land | A8 | `JwFrameLand0` | 3 | 0.341 | 1.0 | landing on one | 1 s / 0.5: A small wooden figure landing on both feet on a marble slab held in a hanging brass frame, one hollow stone knock with a short brass rattle at the very start, then silence, close-mic, dry, no music, no voice |
| frame_latch | B5 | `JwFrameLatch` | 6 | 0.6 | 0.957 | somebody in a wrong frame, twice (the second .28 s on, higher), 2 - 18 m | takes 5 - 8 (used): 1.5 s / 0.5: Loose metal gate latch shaking hard, a continuous rapid rattle of small brass clinks for one second, loud from the very start, many fast clicks, close-mic, dry, no music, no voice — takes 1 - 4 (too faint or too deep): 0.8 s / 0.55: A strained brass latch rattling faster and faster, rapid small metal clicks speeding up over half a second and getting louder, starts at once, close-mic, dry, no music, no voice |
| frame_tip | C38 | `JwFrameTip` | 3 | 0.63 | 0.932 | as it tips, 3 - 28 m | 1.2 s / 0.5: A heavy brass frame suddenly tipping over on its hinge, a loud latch snap at the very start, a quick metal groan, then one hollow brass clang as it hangs, close-mic, dry, no music, no voice |
| light_die | C39 | `JwLightDie` | 6 | 0.6 | 0.766 | then, at its ring, 3 - 26 m | takes 5 - 8 (used): 1 s / 0.5: A small hover engine losing power, an airy mid-range electric whirr loud at the very start, stutters twice and slides quickly down in pitch to nothing, breathy, no bass, no sub, no explosion, close-mic, dry, no music, no voice — takes 1 - 4 (too faint or too deep): 1 s / 0.5: A futuristic hover beam switching off, a warm mid-range hum loud at the very start flickering twice and sliding down in pitch to silence, no explosion, no deep bass rumble, no music, no voice |
| frame_lamp | C40 | `JwFrameLamp` | 3 | 1.06 | 0.954 | the right frame's lamp, 3 - 30 m | 1.2 s / 0.5: A brass lamp lighting up, one warm clear pleasant chime at the very start with a soft glowing shimmer fading away, close-mic, no melody, no music, no voice |

### The room (E)

| kind | list | file | picked | game length (s) | volume in code | when | length / influence: prompt |
|---|---|---|---|---|---|---|---|
| hall_tone | E1 | `JwHallTone` | 4 | 15.0 | 0.222 | flat | 15 s / 0.4: The very quiet air of an enormous marble hall, soft low spacious room tone with a faint distant breath of air, perfectly steady, no footsteps, no machines, no beats, no music, no voice, seamless loop |
| pit_tone | E2 | `JwPitTone` | 2 | 12.0 | 0.222 | flat, near a dust pit | 12 s / 0.4: Deep hollow quiet air rising from a dark pit, soft low airy drone with a little fine powder trickling down now and then, no beats, no music, no voice, seamless loop |
| vat_lap | E3 | `JwVatLap` | 4 | 12.0 | 0.229 | flat, softer the higher one is | 12 s / 0.4: A wide calm indoor pool gently lapping against stone pillars, soft irregular small water movements in a large hall, no waves, no birds, no music, no voice, seamless loop |
| trough_flow | E4 | `JwTroughFlow` | 1 | 8.0 | 0.527 | along each trough, 3 - 18 m | 8 s / 0.45: Water churning steadily in a long stone trough stirred by slow turning wheels, continuous soft gurgling flow, constant loudness, close-mic, no music, no voice, seamless loop |
| shaft_hum | E5 | `JwShaftHum` | 3 | 8.0 | 0.249 | along the shafts over the stones, 3 - 18 m | 8 s / 0.45: A long iron drive shaft turning steadily overhead, soft low mechanical hum with a faint dry bearing rub, constant, no ticking, no clanks, no music, no voice, seamless loop |
| beam_hum | E6 | `JwBeamHum` | 2 | 8.0 | 0.249 | along the three lights, 2 - 12 m | 8 s / 0.45: A calm steady beam of light energy, soft warm mid-range hovering hum with a gentle airy shimmer, constant loudness, no beeps, no buzzing, no deep bass, no music, no voice, seamless loop |
| prism_hum | E7 | `JwPrismHum` | 3 | 8.0 | 0.249 | at the two crystals, 2 - 14 m | 8 s / 0.45: Three calm beams of light energy humming together, soft airy higher hovering hum of three close steady tones, gentle, constant loudness, no beeps, no buzzing, no melody, no voice, seamless loop |
| loft_drip | E8, C34 | `JwLoftDrip0` | 3 | 0.59 | 0.394 | every 3 - 9 s somewhere on the vat; the drops off a pad | 0.7 s / 0.5: One tiny water drip far below into a large pool, one small soft plink at the very start with a long hall echo, no music, no voice |
| crown_room | E9 | `JwCrownRoom` | 4 | 12.0 | 0.177 | flat, on the crown stand | 12 s / 0.4: A small quiet carpeted treasure chamber, very soft warm muffled room tone, almost silence, perfectly steady, no machines, no beats, no music, no voice, seamless loop |

Not used: `arm_drip` (eight takes, faint or all hiss; the loft's drops do for it) and `light_air` (takes 1 - 4, 6 s / .55: "Fast air streaming past while gliding at high speed, a continuous soft bright airy whoosh of rushing wind, breathy and smooth, exactly the same loudness from start to end, seamless loop, no engine, no hum, no gusts, no pass-by, no deep rumble, no music, no voice": each one a pass-by, not a
steady rush, so light_wind take 3 was brightened instead: bake.py `airy`). `arm_swing` goes through `airy` too: its takes are nearly all under 90 Hz.

Run: `uv run --no-project --python <a uv Python 3.12+> --with miniaudio --with numpy python -I bake.py <this folder> <project root>`,
or only some kinds with a third argument, e.g. `claw_,pit_thud`
(on this PC give `C:/Users/Makebot2/AppData/Roaming/uv/python/cpython-3.13.18-windows-x86_64-none/python.exe`).
