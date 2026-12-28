# R1121 (user 12-28: "전체 사운드 다 넣어주고 그 중에서 가장 잘 어울리는 소리로 넣어줘"; the list:
# Docs/PawnRush/PAWN_RUSH_ROYAL_MENAGERIE_SFX.md): the royal menagerie's sounds. The takes are ElevenLabs sound effects
# (flow "R1121 왕실 동물원 소리" NO8zt86VVU2SCdXraaCK, eleven_text_to_sound_v3; prompts.md, sessions.txt) in
# raw/<kind>_<n>.mp3 (not in git: ArtSource mp3s are ignored). This script measures every take and picks by the numbers (the
# AI cannot listen), or what picks.json names ({"meat_drag": 3}), and writes Assets/Resources/RoyalMenagerieSfx/<Name>.wav
# (RoyalMenagerieSound.cs plays them) with a .meta beside each new clip. Every take, trimmed the same way, goes to takes/ for
# listening. The royal ice pond's bake.py with this map's kinds.
#   uv run --no-project --python <a uv Python 3.12+> --with miniaudio --with numpy python -I bake.py <this folder> <project root> [kinds,|steps]
import os, sys, json, wave, hashlib, numpy as np, miniaudio

S, ROOT = sys.argv[1], sys.argv[2]
sys.path.insert(0, os.path.join(ROOT, 'ArtSource/Loading/SwordPick/Sound'))
from coin2 import rings

SR = 44100
OUT_REL = 'Assets/Resources/RoyalMenagerieSfx'
OUT = os.path.join(ROOT, OUT_REL)
TAKES = os.path.join(S, 'takes')

# kind: (file name, loop, longest it may ring on after its loudest point (s; loops: None), starts with a build-up,
#        a ringing tone is what it is meant to have)
KINDS = {
    # A, the floors: the tigers' hill, the giraffes' hide (and the orangutans' palm), a crocodile's wet planks, the rope net
    'grass_land':    ('RmGrassLand0',    False, .3,  False, False),
    'hide_land':     ('RmHideLand0',     False, .3,  False, True),
    'wet_land':      ('RmWetPlankLand0', False, .35, False, True),
    'climb_rope':    ('RmClimbRope',     True,  None, False, True),
    # B, the warnings
    'tiger_growl':     ('RmTigerGrowl0',     False, .55, True,  True),
    'elephant_notice': ('RmElephantNotice0', False, .5,  True,  True),
    'trunk_inhale':    ('RmTrunkInhale',     False, .12, True,  True),
    'roo_stamp':       ('RmRooStamp0',       False, .25, False, True),
    'giraffe_warn':    ('RmGiraffeWarn',     False, .8,  True,  True),
    'claw_open':       ('RmClawOpen',        False, .25, True,  True),
    'croc_well':       ('RmCrocWell',        False, .35, True,  True),
    # C1 - C17, the tigers
    'tiger_rump':      ('RmTigerRump0',      False, .45, True,  False),
    'tiger_spring':    ('RmTigerSpring0',    False, .4,  False, True),
    'tiger_paw_grass': ('RmTigerPawGrass0',  False, .2,  False, True),
    'tiger_paw_stone': ('RmTigerPawStone0',  False, .22, False, True),
    'tiger_rush':      ('RmTigerRush0',      False, .5,  True,  True),
    'tiger_brake':     ('RmTigerBrake0',     False, .5,  True,  True),
    'tiger_bite':      ('RmTigerBite0',      False, .3,  False, True),
    'tiger_tear':      ('RmTigerTear0',      False, .5,  True,  True),
    'tiger_turn_paw':  ('RmTigerTurnPaw0',   False, .2,  False, True),
    'meat_drag':       ('RmMeatDrag',        True,  None, False, False),
    'meat_drop':       ('RmMeatDrop0',       False, .3,  False, True),
    'tiger_chew':      ('RmTigerChew0',      False, .55, True,  True),
    'meat_rope':       ('RmMeatRope0',       False, .6,  True,  True),
    'winch_turn':      ('RmWinchTurn',       True,  None, False, True),
    'rope_sway':       ('RmRopeSway0',       False, .4,  True,  True),
    'tiger_hit':       ('RmTigerHit0',       False, .45, False, True),
    'tiger_shove':     ('RmTigerShove',      False, .3,  False, True),
    # C18 - C36, the elephants
    'elephant_step_marble': ('RmElephantStepMarble0', False, .4, False, True),
    'elephant_step_wood':   ('RmElephantStepWood0',   False, .4, False, True),
    'elephant_rumble':      ('RmElephantRumble0',     False, 1.0, True, True),
    'trunk_reach':     ('RmTrunkReach0',     False, .25, True,  False),
    'trunk_coil':      ('RmTrunkCoil0',      False, .4,  False, True),
    'trunk_lift':      ('RmTrunkLift',       False, .7,  True,  True),
    'trunk_peer':      ('RmTrunkPeer',       False, .3,  True,  True),
    'trunk_unwind':    ('RmTrunkUnwind',     False, .25, True,  True),
    'pawn_spin':       ('RmPawnSpin',        False, .8,  True,  True),
    'elephant_trumpet': ('RmElephantTrumpet0', False, 1.1, True, True),
    'trunk_empty':     ('RmTrunkEmpty0',     False, .75, True,  True),
    'elephant_ear':    ('RmElephantEar0',    False, .3,  True,  True),
    'trunk_snuffle':   ('RmTrunkSnuffle0',   False, .5,  True,  True),
    'elephant_tail':   ('RmElephantTail0',   False, .2,  False, True),
    'wall_elephant_breath': ('RmWallElephantBreath0', False, 1.9, True, True),
    'wall_elephant_munch':  ('RmWallElephantMunch0',  False, .9,  True, True),
    'saddle_jingle':   ('RmSaddleJingle0',   False, .4,  False, True),
    'net_creak':       ('RmNetCreak0',       False, .5,  True,  True),
    'hay_pull':        ('RmHayPull0',        False, .5,  True,  False),
    # C37 - C48, the kangaroos
    'roo_hop':         ('RmRooHop0',         False, .22, False, True),
    'roo_leap':        ('RmRooLeap0',        False, .4,  False, True),
    'roo_air':         ('RmRooAir',          False, .6,  True,  False),
    'roo_land':        ('RmRooLand0',        False, .35, False, True),
    'pouch_in':        ('RmPouchIn0',        False, .4,  False, True),
    'pouch_shut':      ('RmPouchShut',       False, .3,  True,  True),
    'pouch_ride':      ('RmPouchRide0',      False, .3,  False, True),
    'pouch_pour':      ('RmPouchPour',       False, .4,  True,  True),
    'pouch_roll':      ('RmPouchRoll',       False, .45, True,  True),
    'pouch_bounce':    ('RmPouchBounce',     False, .4,  False, True),
    'roo_sniff':       ('RmRooSniff0',       False, .45, True,  True),
    'roo_tail':        ('RmRooTail0',        False, .25, False, True),
    # C49 - C58, the giraffes
    'neck_rise':       ('RmNeckRise',        False, .9,  True,  True),
    'neck_lower':      ('RmNeckLower',       False, 1.0, True,  True),
    'neck_rest':       ('RmNeckRest0',       False, .3,  False, True),
    'leaf_bite':       ('RmLeafBite0',       False, .35, False, False),
    'branch_tear':     ('RmBranchTear0',     False, .55, True,  False),
    'giraffe_chew':    ('RmGiraffeChew0',    False, .4,  True,  True),
    'giraffe_breath':  ('RmGiraffeBreath0',  False, .8,  True,  True),
    'giraffe_hoof':    ('RmGiraffeHoof0',    False, .25, False, True),
    'giraffe_tail':    ('RmGiraffeTail0',    False, .2,  True,  False),
    'neck_slide':      ('RmNeckSlide',       False, .5,  True,  False),
    # C59 - C66, the crabs
    'crab_leg':        ('RmCrabLeg0',        False, .1,  False, True),
    'claw_snap':       ('RmClawSnap0',       False, .3,  False, True),
    'claw_miss':       ('RmClawMiss0',       False, .3,  False, True),
    'crab_lift':       ('RmCrabLift',        False, .35, True,  True),
    'crab_shake':      ('RmCrabShake0',      False, .3,  True,  True),
    'crab_set':        ('RmCrabSet',         False, .4,  False, True),
    'crab_rock':       ('RmCrabRock0',       False, .35, True,  True),
    'crab_bubble':     ('RmCrabBubble0',     False, .9,  True,  True),
    # C67 - C77, the crocodiles and their bridge
    'croc_swim':       ('RmCrocSwim',        True,  None, False, False),
    'croc_lunge':      ('RmCrocLunge0',      False, .5,  False, False),
    'croc_bite':       ('RmCrocBite0',       False, .3,  False, True),
    'croc_clack':      ('RmCrocClack0',      False, .3,  False, True),
    'croc_drag':       ('RmCrocDrag',        False, .5,  True,  True),
    'croc_fall':       ('RmCrocFall0',       False, .8,  False, False),
    'croc_roll':       ('RmCrocRoll',        False, 1.2, True,  False),
    'croc_sink':       ('RmCrocSink0',       False, .7,  True,  True),
    'plank_thump':     ('RmPlankThump0',     False, .4,  False, True),
    'plank_creak':     ('RmPlankCreak0',     False, .4,  True,  True),
    'plank_drip':      ('RmPlankDrip0',      False, 1.2, True,  True),
    # C78 - C94, the orangutans
    'orang_drum':      ('RmOrangDrum0',      False, .2,  False, True),
    'orang_dance':     ('RmOrangDance0',     False, .25, False, True),
    'orang_nose':      ('RmOrangNose0',      False, .5,  True,  True),
    'orang_scratch':   ('RmOrangScratch0',   False, .55, True,  False),
    'orang_kiss':      ('RmOrangKiss0',      False, .3,  False, True),
    'orang_flop':      ('RmOrangFlop0',      False, .35, False, True),
    'orang_bum':       ('RmOrangBum0',       False, .2,  False, True),
    'orang_knuckle':   ('RmOrangKnuckle0',   False, .28, False, True),
    'palm_under':      ('RmPalmUnder',       False, .25, True,  False),
    'palm_lift':       ('RmPalmLift',        False, .6,  True,  False),
    'orang_peer':      ('RmOrangPeer0',      False, .45, True,  True),
    'palm_up':         ('RmPalmUp',          False, .7,  True,  True),
    'palm_down':       ('RmPalmDown',        False, .7,  True,  True),
    'palm_set':        ('RmPalmSet0',        False, .3,  False, True),
    'palm_empty':      ('RmPalmEmpty0',      False, .6,  True,  True),
    'orang_wave':      ('RmOrangWave0',      False, .4,  True,  False),
    'orang_laugh':     ('RmOrangLaugh0',     False, 2.4, True,  True),
    'orang_snicker':   ('RmOrangSnicker0',   False, .9,  True,  True),
    # D, falling into the kangaroos' ditch
    'ditch_thud':      ('RmDitchThud',       False, .4,  False, False),
    # E, the place itself
    'falls_far':       ('RmFallsFar',        True,  None, False, False),
    'falls_near':      ('RmFallsNear',       True,  None, False, False),
    'falls_lip':       ('RmFallsLip',        True,  None, False, False),
    'pond_lap':        ('RmPondLap',         True,  None, False, False),
    'reeds':           ('RmReeds',           True,  None, False, False),
    'hill_wind':       ('RmHillWind',        True,  None, False, False),
    'cage_hum':        ('RmCageHum',         True,  None, False, True),
    'cage_tick':       ('RmCageTick0',       False, .4,  False, True),
    'zoo_tone':        ('RmZooTone',         True,  None, False, True),
    'zoo_far':         ('RmZooFar0',         False, 1.4, True,  True),
    'high_wind':       ('RmHighWind',        True,  None, False, False),
    'telescope':       ('RmTelescope0',      False, .7,  True,  True),
}
# kinds kept as several clips <File>0 .. : their best takes by the numbers
MULTI = {'grass_land': 3, 'hide_land': 3, 'wet_land': 3,
         'tiger_growl': 3, 'elephant_notice': 2, 'roo_stamp': 3,
         'tiger_rump': 2, 'tiger_spring': 2, 'tiger_paw_grass': 3, 'tiger_paw_stone': 4, 'tiger_rush': 2, 'tiger_brake': 2,
         'tiger_bite': 2, 'tiger_tear': 3, 'tiger_turn_paw': 2, 'meat_drop': 2, 'tiger_chew': 2, 'meat_rope': 3, 'rope_sway': 2,
         'tiger_hit': 2,
         'elephant_step_marble': 3, 'elephant_step_wood': 3, 'elephant_rumble': 2, 'trunk_reach': 2, 'trunk_coil': 2,
         'elephant_trumpet': 3, 'trunk_empty': 2, 'elephant_ear': 3, 'trunk_snuffle': 3, 'elephant_tail': 2,
         'wall_elephant_breath': 2, 'wall_elephant_munch': 3, 'saddle_jingle': 3, 'net_creak': 3, 'hay_pull': 2,
         'roo_hop': 3, 'roo_leap': 2, 'roo_land': 3, 'pouch_in': 2, 'pouch_ride': 2, 'roo_sniff': 3, 'roo_tail': 2,
         'neck_rest': 2, 'leaf_bite': 3, 'branch_tear': 2, 'giraffe_chew': 3, 'giraffe_breath': 2, 'giraffe_hoof': 3, 'giraffe_tail': 2,
         'crab_leg': 5, 'claw_snap': 2, 'claw_miss': 2, 'crab_shake': 4, 'crab_rock': 3, 'crab_bubble': 2,
         'croc_lunge': 2, 'croc_bite': 2, 'croc_clack': 2, 'croc_fall': 2, 'croc_sink': 2, 'plank_thump': 2, 'plank_creak': 3, 'plank_drip': 2,
         'orang_drum': 4, 'orang_dance': 3, 'orang_nose': 2, 'orang_scratch': 2, 'orang_kiss': 3, 'orang_flop': 3, 'orang_bum': 3,
         'orang_knuckle': 3, 'orang_peer': 2, 'palm_set': 2, 'palm_empty': 2, 'orang_wave': 2, 'orang_laugh': 3, 'orang_snicker': 2,
         'cage_tick': 3, 'zoo_far': 4, 'telescope': 2}
# A kind baked from another kind's takes: (that kind, its rank by the numbers - 0 the best).
SAME = {}
# Every one-shot is peak-normalised to this and every loop's RMS to LoopRms (its peak no higher than OneShotPeak);
# how loud each is heard is the code's (RoyalMenagerieSound's volumes).
OneShotPeak, LoopRms = -1.0, -20.0
# A sound's build-up kept no longer than this (s before its loudest point; faded in).
LEADMAX = {'grass_land': .02, 'hide_land': .02, 'wet_land': .02,
           'tiger_growl': .6, 'elephant_notice': .15, 'trunk_inhale': .43, 'roo_stamp': .02, 'giraffe_warn': .3, 'claw_open': .12, 'croc_well': .4,
           'tiger_rump': .3, 'tiger_spring': .04, 'tiger_paw_grass': .02, 'tiger_paw_stone': .02, 'tiger_rush': .8, 'tiger_brake': .12,
           'tiger_bite': .04, 'tiger_tear': .15, 'tiger_turn_paw': .03, 'meat_drop': .03, 'tiger_chew': .3, 'meat_rope': .15, 'rope_sway': .2,
           'tiger_hit': .02, 'tiger_shove': .02,
           'elephant_step_marble': .04, 'elephant_step_wood': .04, 'elephant_rumble': .8, 'trunk_reach': .12, 'trunk_coil': .04, 'trunk_lift': .5,
           'trunk_peer': .1, 'trunk_unwind': .45, 'pawn_spin': .15, 'elephant_trumpet': .9, 'trunk_empty': .1, 'elephant_ear': .1,
           'trunk_snuffle': .3, 'elephant_tail': .03, 'wall_elephant_breath': .8, 'wall_elephant_munch': .4, 'saddle_jingle': .05,
           'net_creak': .25, 'hay_pull': .15,
           'roo_hop': .02, 'roo_leap': .04, 'roo_air': .5, 'roo_land': .02, 'pouch_in': .04, 'pouch_shut': .15, 'pouch_ride': .03, 'pouch_pour': .25,
           'pouch_roll': .2, 'pouch_bounce': .03, 'roo_sniff': .3, 'roo_tail': .03,
           'neck_rise': .8, 'neck_lower': .7, 'neck_rest': .03, 'leaf_bite': .06, 'branch_tear': .2, 'giraffe_chew': .2, 'giraffe_breath': .3,
           'giraffe_hoof': .03, 'giraffe_tail': .1, 'neck_slide': .35,
           'crab_leg': .01, 'claw_snap': .02, 'claw_miss': .02, 'crab_lift': .2, 'crab_shake': .1, 'crab_set': .05, 'crab_rock': .15, 'crab_bubble': .4,
           'croc_lunge': .06, 'croc_bite': .02, 'croc_clack': .02, 'croc_drag': .2, 'croc_fall': .05, 'croc_roll': .5, 'croc_sink': .3,
           'plank_thump': .04, 'plank_creak': .2, 'plank_drip': .8,
           'orang_drum': .02, 'orang_dance': .03, 'orang_nose': .5, 'orang_scratch': .3, 'orang_kiss': .04, 'orang_flop': .04, 'orang_bum': .02,
           'orang_knuckle': .03, 'palm_under': .12, 'palm_lift': .5, 'orang_peer': .2, 'palm_up': .4, 'palm_down': .4, 'palm_set': .03,
           'palm_empty': .3, 'orang_wave': .25, 'orang_laugh': 2.6,
           'ditch_thud': .03, 'cage_tick': .03, 'zoo_far': .8, 'telescope': .35}
LoopFade, LoopLongest = .35, 6.0
# kinds whose first four takes came out too faint (noise under them): only the second four count
SECOND = set()
# takes that run on evenly to their end, cut to what the thing does: (from s, faded in over s, long s, faded out over s)
# (user 12-28, the orangutan's laugh: both its bouts with the gasp between them; the short chuckle is the start of a laugh that is not used whole)
SHAPE = {'orang_laugh': (.09, .01, 2.52, .10), 'orang_snicker': (.10, .02, .92, .10), 'orang_snicker1': (.43, .01, .84, .10)}
# takes brighter than the thing they are for, their top rolled off above this (Hz, 6 dB an octave)
SOFTER = {}
# loops whose slow swells are taken out (its takes come and go by 2 dB and more)
EVEN = {'climb_rope', 'meat_drag', 'winch_turn', 'croc_swim', 'falls_far', 'falls_near', 'falls_lip', 'reeds', 'hill_wind', 'cage_hum', 'high_wind'}
NATIVE = {k for k, v in KINDS.items() if v[1]}   # loop-mode takes: already seamless, kept whole

# How loud each is heard, close to it, at the settings' default effects volume (PAWN_RUSH_AUDIO.md section 0; the
# list's tables); bake.py prints the AudioSource volume that gives it (`vol`), which the code's table carries.
EFFECTS = .8
HEARD = dict(grass_land=-24, hide_land=-23, wet_land=-23, climb_rope=-30,
             tiger_growl=-20, elephant_notice=-24, trunk_inhale=-19, roo_stamp=-21, giraffe_warn=-21, claw_open=-20, croc_well=-18,
             tiger_rump=-31, tiger_spring=-22, tiger_paw_grass=-20, tiger_paw_stone=-19, tiger_rush=-21, tiger_brake=-24, tiger_bite=-24,
             tiger_tear=-25, tiger_turn_paw=-31, meat_drag=-31, meat_drop=-27, tiger_chew=-31, meat_rope=-27, winch_turn=-32, rope_sway=-34,
             tiger_hit=-18, tiger_shove=-21,
             elephant_step_marble=-25, elephant_step_wood=-25, elephant_rumble=-27, trunk_reach=-22, trunk_coil=-19, trunk_lift=-25, trunk_peer=-29,
             trunk_unwind=-20, pawn_spin=-24, elephant_trumpet=-18, trunk_empty=-24, elephant_ear=-31, trunk_snuffle=-31, elephant_tail=-34,
             wall_elephant_breath=-30, wall_elephant_munch=-29, saddle_jingle=-31, net_creak=-28, hay_pull=-31,
             roo_hop=-26, roo_leap=-20, roo_air=-27, roo_land=-20, pouch_in=-22, pouch_shut=-28, pouch_ride=-30, pouch_pour=-23, pouch_roll=-26,
             pouch_bounce=-21, roo_sniff=-32, roo_tail=-31,
             neck_rise=-21, neck_lower=-23, neck_rest=-27, leaf_bite=-27, branch_tear=-25, giraffe_chew=-30, giraffe_breath=-32, giraffe_hoof=-29,
             giraffe_tail=-33, neck_slide=-25,
             crab_leg=-30, claw_snap=-18, claw_miss=-21, crab_lift=-25, crab_shake=-23, crab_set=-25, crab_rock=-32, crab_bubble=-34,
             croc_swim=-33, croc_lunge=-19, croc_bite=-18, croc_clack=-20, croc_drag=-21, croc_fall=-20, croc_roll=-21, croc_sink=-30,
             plank_thump=-24, plank_creak=-31, plank_drip=-34,
             orang_drum=-25, orang_dance=-28, orang_nose=-29, orang_scratch=-29, orang_kiss=-26, orang_flop=-27, orang_bum=-26, orang_knuckle=-24,
             palm_under=-24, palm_lift=-24, orang_peer=-26, palm_up=-22, palm_down=-22, palm_set=-25, palm_empty=-26, orang_wave=-31, orang_laugh=-19, orang_snicker=-22,
             ditch_thud=-21,
             falls_far=-33, falls_near=-28, falls_lip=-32, pond_lap=-34, reeds=-37, hill_wind=-35, cage_hum=-38, cage_tick=-36, zoo_tone=-38,
             zoo_far=-36, high_wind=-34, telescope=-34)
# Where the thing's own sound lies (Hz, the middle of its energy; outside it a take loses 1.5 a octave): what a heavy pad, a
# wooden joint, a claw's edge or a leaf sounds like. And the sounds that are one event: a take with a second as loud loses 2 each.
FIT = dict(tiger_growl=(60, 500), elephant_notice=(90, 900), trunk_inhale=(300, 3500), roo_stamp=(60, 500), giraffe_warn=(150, 1800),
           claw_open=(700, 5000), croc_well=(60, 700),
           tiger_rump=(300, 5000), tiger_spring=(80, 1500), tiger_paw_grass=(250, 5000), tiger_paw_stone=(250, 4000), tiger_rush=(80, 1800),
           tiger_brake=(300, 4000), tiger_bite=(100, 2000), tiger_tear=(300, 4000), tiger_turn_paw=(250, 4000), meat_drag=(150, 2500),
           meat_drop=(60, 900), tiger_chew=(150, 2500), meat_rope=(150, 2000), winch_turn=(200, 2500), rope_sway=(150, 2500),
           tiger_hit=(60, 700), tiger_shove=(60, 700),
           elephant_step_marble=(150, 2500), elephant_step_wood=(150, 2000), elephant_rumble=(30, 350), trunk_reach=(200, 3000), trunk_coil=(80, 1200),
           trunk_lift=(100, 1500), trunk_peer=(200, 3000), trunk_unwind=(200, 3000), pawn_spin=(200, 3000), elephant_trumpet=(400, 2500),
           trunk_empty=(150, 2000), elephant_ear=(100, 2000), trunk_snuffle=(200, 3000), elephant_tail=(200, 4000), wall_elephant_breath=(80, 1500),
           wall_elephant_munch=(200, 3500), saddle_jingle=(1500, 9000), net_creak=(200, 2500), hay_pull=(700, 7000),
           roo_hop=(50, 600), roo_leap=(60, 900), roo_air=(200, 3000), roo_land=(40, 500), pouch_in=(80, 1200), pouch_shut=(150, 2500),
           pouch_ride=(80, 1500), pouch_pour=(100, 2000), pouch_roll=(100, 2000), pouch_bounce=(150, 2500), roo_sniff=(500, 5000), roo_tail=(60, 900),
           neck_rise=(80, 1500), neck_lower=(80, 1500), neck_rest=(150, 2500), leaf_bite=(700, 6000), branch_tear=(700, 6000), giraffe_chew=(300, 4000),
           giraffe_breath=(200, 3000), giraffe_hoof=(100, 1500), giraffe_tail=(400, 5000), neck_slide=(300, 4000),
           crab_leg=(800, 7000), claw_snap=(500, 5000), claw_miss=(500, 5000), crab_lift=(200, 3500), crab_shake=(300, 4000), crab_set=(100, 2000),
           crab_rock=(400, 5000), crab_bubble=(400, 5000),
           croc_swim=(150, 2000), croc_lunge=(200, 3000), croc_bite=(80, 1500), croc_clack=(150, 2500), croc_drag=(100, 2000), croc_fall=(100, 2500),
           croc_roll=(150, 3000), croc_sink=(100, 2000), plank_thump=(60, 900), plank_creak=(200, 2500), plank_drip=(500, 5000),
           orang_drum=(60, 800), orang_dance=(60, 1200), orang_nose=(200, 3500), orang_scratch=(700, 6000), orang_kiss=(700, 6000), orang_flop=(60, 800),
           orang_bum=(100, 1800), orang_knuckle=(60, 800), palm_under=(150, 3000), palm_lift=(100, 2000), orang_peer=(150, 1500), palm_up=(80, 1500),
           palm_down=(80, 1500), palm_set=(50, 800), palm_empty=(100, 1200), orang_wave=(150, 3000), orang_laugh=(200, 2000), orang_snicker=(200, 2000), ditch_thud=(50, 800),
           falls_far=(100, 1500), falls_near=(200, 3500), falls_lip=(200, 3000), pond_lap=(200, 2500), reeds=(700, 7000), hill_wind=(80, 1200),
           cage_hum=(60, 900), cage_tick=(700, 7000), zoo_tone=(80, 2500), zoo_far=(200, 3000), high_wind=(80, 1200), telescope=(400, 5000),
           climb_rope=(150, 2500), grass_land=(80, 1500), hide_land=(60, 1000), wet_land=(80, 1500))
ONCE = {'roo_stamp', 'tiger_spring', 'tiger_paw_grass', 'tiger_paw_stone', 'tiger_bite', 'tiger_turn_paw', 'meat_drop', 'tiger_hit', 'tiger_shove',
        'elephant_step_marble', 'elephant_step_wood', 'trunk_coil', 'elephant_ear', 'roo_hop', 'roo_leap', 'roo_land', 'pouch_in', 'pouch_bounce',
        'neck_rest', 'giraffe_hoof', 'crab_leg', 'claw_snap', 'claw_miss', 'crab_set', 'croc_bite', 'croc_clack', 'croc_fall', 'croc_lunge', 'plank_thump',
        'orang_drum', 'orang_dance', 'orang_kiss', 'orang_flop', 'orang_bum', 'orang_knuckle', 'palm_set', 'ditch_thud', 'grass_land', 'hide_land',
        'wet_land', 'cage_tick'}
for _k, _n in MULTI.items():
    for _i in range(1, _n):
        KINDS[f'{_k}{_i}'] = (KINDS[_k][0][:-1] + str(_i),) + KINDS[_k][1:]
        SAME[f'{_k}{_i}'] = (_k, _i)
        HEARD[f'{_k}{_i}'] = HEARD[_k]
        if _k in LEADMAX: LEADMAX[f'{_k}{_i}'] = LEADMAX[_k]


# User 12-28 ("호랑이 발 소리 더 잘 들리면 좋을 듯"): the first picks were nearly all under 150 Hz, which most speakers do not give
# back. These kinds are measured by what is left above 200 Hz, and their low end is halved so that it does not eat the clip's level.
SMALL = ('tiger_paw', 'tiger_turn_paw', 'elephant_step', 'pouch_bounce', 'neck_rest', 'orang_laugh', 'orang_snicker')
# short sounds whose first instant alone is loud: brought up to HEARD through a limiter (Most dB at most), or they drown
LOUDER, Most = ('trunk_inhale', 'roo_', 'claw_', 'croc_', 'tiger_hit', 'tiger_shove', 'tiger_spring', 'tiger_paw', 'tiger_growl', 'tiger_rush',
                'elephant_step', 'elephant_trumpet', 'trunk_', 'pouch_', 'neck_', 'giraffe_warn', 'crab_shake', 'crab_set', 'crab_lift',
                'orang_', 'palm_', 'ditch_thud', 'grass_land', 'hide_land', 'wet_land', 'plank_thump', 'tiger_bite', 'tiger_brake', 'tiger_turn_paw'), 7.0
MoreMost = {k: 10.0 for k in ('tiger_hit', 'claw_snap', 'claw_miss', 'croc_bite', 'croc_clack', 'trunk_coil', 'roo_land', 'roo_leap', 'roo_stamp', 'claw_open')}
MoreMost.update({f'{k}{i}': 10.0 for k in list(MoreMost) for i in range(1, 4)})


def limited(y, gain_db, top=10 ** (OneShotPeak / 20)):
    y = y * 10 ** (gain_db / 20)
    w = int(.002 * SR)
    a = np.abs(np.concatenate([np.zeros(w), y, np.zeros(w)]))
    peak = np.lib.stride_tricks.sliding_window_view(a, 2 * w + 1).max(axis=1)
    g = np.minimum(1.0, top / np.maximum(peak, 1e-9))
    back = np.exp(-1.0 / (.06 * SR))                  # let go over 60 ms
    for i in range(1, len(g)): g[i] = min(g[i], 1 - (1 - g[i - 1]) * back)
    k = np.concatenate([np.full(w // 2, g[0]), g, np.full(w - w // 2 - 1, g[-1])])
    return y * np.convolve(k, np.ones(w) / w, 'valid')


def above(x, hz, low=0.0):
    # what lies under hz turned down to `low` of itself (12 dB an octave)
    f = np.fft.rfftfreq(len(x), 1 / SR)
    g = f ** 2 / (f ** 2 + hz ** 2)
    return np.fft.irfft(np.fft.rfft(x) * (low + (1 - low) * g), len(x))


def lighter(x): return above(x, 150.0, .5)


def loudness(y, loop, small=False):
    if small: y = above(y, 200.0)
    if loop: return db(np.sqrt((y * y).mean()))
    w = int(SR * .4)
    if len(y) <= w: return db(np.sqrt((y * y).mean()))
    c = np.cumsum(np.concatenate([[0.0], y * y]))
    return db(np.sqrt(((c[w:] - c[:-w]) / w).max()))


META = """fileFormatVersion: 2
guid: {g}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 48000
    compressionFormat: 0
    quality: 1
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {{}}
  forceToMono: 1
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def load_mp3(p):
    d = miniaudio.decode_file(p, output_format=miniaudio.SampleFormat.FLOAT32, nchannels=1, sample_rate=SR)
    x = np.frombuffer(d.samples, dtype=np.float32).astype(np.float64)
    # nothing under 40 Hz is heard on a player's speakers, and it eats a clip's level (a third of these takes carry it)
    f = np.fft.rfftfreq(len(x), 1 / SR)
    return np.fft.irfft(np.fft.rfft(x) * (f ** 4 / (f ** 4 + 40.0 ** 4)), len(x))


def even(x, win=.35):
    # a loop's slow swells taken out, round its end
    n, w = len(x), int(win * SR)
    k = np.zeros(n)
    k[:w] = np.hanning(w)
    k = np.roll(k / k.sum(), -(w // 2))
    e = np.sqrt(np.maximum(np.fft.irfft(np.fft.rfft(x * x) * np.fft.rfft(k), n), 1e-10))
    return x / np.maximum(e, e.max() * .03) * e.mean()


def env(x, win=0.005):
    n = max(1, int(SR * win))
    return np.sqrt(np.convolve(x * x, np.ones(n) / n, mode='same') + 1e-12)


def db(v):
    return 20 * np.log10(max(v, 1e-9))


def seamless(x, kind=None):
    if kind in NATIVE: return x.copy()
    # the take's quiet head and tail cut off (its first and last 5 % of loudness), then its end crossfaded into its start:
    # the sample after the last is the first again
    e = env(x, .05)
    on = np.where(e > e.max() * .25)[0]
    a, b = (on[0], on[-1]) if len(on) else (0, len(x))
    x = x[a:b + 1]
    x = x[:int(LoopLongest * SR) + int(LoopFade * SR)]
    f = min(int(LoopFade * SR), len(x) // 3)
    body = x[f:].copy()
    k = np.linspace(0, np.pi / 2, f)
    body[-f:] = body[-f:] * np.cos(k) + x[:f] * np.sin(k)
    return body


def measure(x, kind):
    _, loop, _, _, _ = KINDS[kind]
    if loop: x = seamless(x, kind)
    e = env(x)
    top = e.max()
    power = np.abs(np.fft.rfft(x)) ** 2
    m0 = float(np.fft.rfftfreq(len(x), 1 / SR)[np.searchsorted(np.cumsum(power), power.sum() / 2)])   # the middle of its energy
    m = dict(mid=m0, peak=db(np.abs(x).max()), rms=db(np.sqrt((x * x).mean())), length=len(x) / SR, rings=len(rings(x)))
    if loop:
        # How steady it is (the spread of its half-second loudness, dB) and how well its end meets its start.
        w = int(SR * .5)
        parts = [db(np.sqrt((x[i:i + w] ** 2).mean())) for i in range(0, len(x) - w, w)]
        m['spread'] = float(np.std(parts)) if parts else 0.0
        k = int(SR * .02)
        m['seam'] = abs(db(np.sqrt((x[-k:] ** 2).mean())) - db(np.sqrt((x[:k] ** 2).mean())))
        m['jump'] = float(abs(x[-1] - x[0]) / max(np.abs(x).max(), 1e-9))
        spec = np.abs(np.fft.rfft(x * np.hanning(len(x))))
        f = np.fft.rfftfreq(len(x), 1 / SR)
        m['centroid'] = float((spec * f).sum() / max(spec.sum(), 1e-9))
        return m
    onset = int(np.where(e > top * 0.1)[0][0])
    hit = int(np.argmax(e))
    after = np.where(e[hit:] < top * 10 ** (-40 / 20))[0]
    # events nearly as loud as the loudest, .09 s and more from it
    hop = int(.01 * SR)
    d = np.array([e[i:i + hop].max() for i in range(0, len(e) - hop, hop)]) / top
    peaks = [i for i in range(1, len(d) - 1) if d[i] > .5 and d[i] == d[max(0, i - 9):i + 10].max()]
    m['events'] = len(peaks)
    m['clear'] = db(top) - db(np.percentile(e[int(.02 * SR):-int(.02 * SR)], 15))
    m.update(onset=onset / SR, hit=hit / SR, tail=(after[0] if len(after) else len(x) - hit) / SR)
    return m


def score(m, kind):
    # lower is better
    _, loop, tail, swell, ringing = KINDS[kind]
    s = 0.0
    if m['peak'] < -52: s += 100                     # near silent
    if not loop: s += .2 * max(0.0, 30 - m['clear']) # its own noise comes up with it
    if not ringing: s += 6 * m['rings']              # a ringing tone (a beep) where none belongs
    if kind in FIT:
        lo, hi = FIT[kind]
        s += 1.5 * max(0.0, np.log2(lo / max(m['mid'], 1)), np.log2(m['mid'] / hi))
    if kind in ONCE: s += 2.0 * max(0, m['events'] - 1)
    s += .05 * max(0.0, -12 - m['peak'])             # a faint take brings its noise up when normalised
    if loop:
        s += 2 * m['spread'] + .5 * m['seam'] + 20 * m['jump']
        if m['length'] < 2.0: s += 10                # too short a loop is heard repeating
        return s
    # the clip starts at the take's first sound: what counts is how long after it the loudest point comes
    late = (m['hit'] - m['onset']) if not swell else 0.0   # (a take's silent start is cut off)
    s += 40 * max(0.0, late - (.15 if swell else .04))
    s += 20 * max(0.0, m['tail'] - tail)
    s += 2 * late if not swell else 0.0
    return s


def trim(x, m, kind):
    _, loop, tail, _, _ = KINDS[kind]
    if loop:
        y = seamless(x, kind)
        y *= 10 ** (LoopRms / 20) / max(np.sqrt((y * y).mean()), 1e-9)
        top = np.abs(y).max()
        if top > 10 ** (OneShotPeak / 20): y *= 10 ** (OneShotPeak / 20) / top
        return y
    if kind in SHAPE:
        a, up, long, down = SHAPE[kind]
        y = x[int(a * SR):int((a + long) * SR)].copy()
        up, down = int(up * SR), min(int(down * SR), len(y))
        y[:up] *= np.sin(np.linspace(0, np.pi / 2, up)) ** 2
        y[-down:] *= np.cos(np.linspace(0, np.pi / 2, down)) ** 2
        return y * (10 ** (OneShotPeak / 20) / max(np.abs(y).max(), 1e-9))
    start = max(0, int(m['onset'] * SR) - int(.003 * SR))
    e = env(x)
    top = e.max()
    hit = int(np.argmax(e))
    below = np.where(e[hit:] < top * 10 ** (-48 / 20))[0]
    end = min(len(x), hit + (below[0] if len(below) else len(x) - hit) + int(.02 * SR))
    end = min(end, hit + int((tail + .25) * SR))
    fin_s = .002
    if kind in LEADMAX and hit - start > int(LEADMAX[kind] * SR):
        # faded in over what is kept before the loudest point, so its attack stays whole
        start, fin_s = hit - int(LEADMAX[kind] * SR), min(.35, LEADMAX[kind] * .7)
    y = x[start:end].copy()
    fin = min(len(y), int(fin_s * SR))
    y[:fin] *= np.linspace(0, 1, fin)
    fout = min(len(y), int(.05 * SR))
    y[-fout:] *= np.cos(np.linspace(0, np.pi / 2, fout))
    return y * (10 ** (OneShotPeak / 20) / max(np.abs(y).max(), 1e-9))


def write_wav(p, y, sr=SR):
    os.makedirs(os.path.dirname(p), exist_ok=True)
    if sr != SR:
        t = np.arange(0, len(y) * sr / SR) * SR / sr
        y = np.interp(t, np.arange(len(y)), y)
    with wave.open(p, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr)
        w.writeframes((np.clip(y, -1, 1) * 32767).astype('<i2').tobytes())


def meta(name, out_rel=OUT_REL):
    rel = f'{out_rel}/{name}.wav'
    path = os.path.join(ROOT, rel) + '.meta'
    if os.path.exists(path): return 'kept'
    g = hashlib.md5(('chessfight:' + rel).encode()).hexdigest()
    with open(path, 'w', newline='\n') as f: f.write(META.format(g=g))
    return 'new'


def folder_meta():
    path = OUT + '.meta'
    if os.path.exists(path): return
    g = hashlib.md5(('chessfight:' + OUT_REL).encode()).hexdigest()
    with open(path, 'w', newline='\n') as f:
        f.write(f'fileFormatVersion: 2\nguid: {g}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')


os.makedirs(OUT, exist_ok=True)
folder_meta()
picks_path = os.path.join(S, 'picks.json')
# picks.json: kind -> a take of its own ("3") or of another kind ("door_settle_2"); a kind left out is picked by the numbers.
chosen = json.load(open(picks_path)) if os.path.exists(picks_path) else {}
measured = {}
# `steps` as the third argument (12-20): cut the floors' steps only (below), leaving every other clip as it is.
STEPS_ONLY = len(sys.argv) > 3 and sys.argv[3] == 'steps'
# or the beginnings of kinds, "claw_,pit_thud" (12-26): bake these only, every other clip and the steps left as they are.
ONLY = tuple(sys.argv[3].split(',')) if len(sys.argv) > 3 and not STEPS_ONLY else ()
if ONLY: KINDS = {k: v for k, v in KINDS.items() if k.startswith(ONLY)}
for kind in ({} if STEPS_ONLY else KINDS):
    for n in range(1, 13):
        p = os.path.join(S, 'raw', f'{kind}_{n}.mp3')
        if not os.path.exists(p) or n < 5 and kind in SECOND: continue
        x = load_mp3(p)
        if kind in EVEN: x = even(x)
        if kind in SOFTER: x = np.fft.irfft(np.fft.rfft(x) / np.sqrt(1 + (np.fft.rfftfreq(len(x), 1 / SR) / SOFTER[kind]) ** 2), len(x))
        if kind.startswith(SMALL): x = lighter(x)
        m = measure(x, kind)
        m['take'] = n
        m['score'] = round(score(m, kind), 3)
        measured[f'{kind}_{n}'] = (m, x)
        write_wav(os.path.join(TAKES, f'{kind}_{n}.wav'), trim(x, m, kind), 22050)
report_path = os.path.join(S, 'report.json')
report = json.load(open(report_path, encoding='utf-8')) if (STEPS_ONLY or ONLY) and os.path.exists(report_path) else {}
for kind, (name, loop, _, _, _) in ({} if STEPS_ONLY else KINDS).items():
    base, rank = SAME.get(kind, (kind, 0))
    rows = [measured[k] for k in measured if k.rsplit('_', 1)[0] == base]
    if not rows and kind not in chosen: continue
    best = sorted(rows, key=lambda r: r[0]['score'])[min(rank, len(rows) - 1)] if rows else None
    want = str(chosen[kind] if kind in chosen else best[0]['take'])
    source = want if '_' in want else f'{base}_{want}'
    m, x = measured[source]
    # trimmed as this kind (another kind's take: its own length here)
    y = trim(x, measure(x, kind), kind)
    loud = loudness(y, loop, kind.startswith(SMALL))
    short = HEARD[kind] - db(EFFECTS) - loud
    if kind.startswith(LOUDER) and short > 0:
        y = limited(y, min(short, MoreMost.get(kind, Most)))
        loud = loudness(y, loop, kind.startswith(SMALL))
    lead = 0.0 if loop else int(np.argmax(env(y))) / SR   # the loudest point after the clip's start
    vol = min(1.0, 10 ** ((HEARD[kind] - loud) / 20) / EFFECTS)
    if '_land' in kind:
        # a floor's three landings share one gain in the game (CourseSurfaceSound.landGain): each is written at its own level
        y, loud, vol = y * vol, loud + db(vol), 1.0
    write_wav(os.path.join(OUT, name + '.wav'), y)
    report[kind] = dict(file=name, picked=source, by='picks.json' if kind in chosen else 'numbers', loop=loop,
                        length=round(len(y) / SR, 3), loudness=round(loud, 1), heard=HEARD[kind], vol=round(vol, 3), lead=round(lead, 3),
                        takes=[{k: (round(v, 3) if isinstance(v, float) else v) for k, v in r[0].items()} for r in rows])
    print(f"{kind:14s} {source:16s} {report[kind]['by']:7s} {len(y) / SR:6.2f} s  vol {vol:.3f}  lead {lead:.3f}  meta {meta(name)}  " +
          '  '.join(f"{r[0]['take']}:{r[0]['score']:.2f}" for r in rows))


# A (the list's floors): the floors' own steps, cut one by one out of the walking takes: the STEP_COUNT that stand out most
# kept, each matched to one 50 ms loudness (StepLoud; RoyalMenagerieSound's step gain 0.5 sets them about the dry steps'
# -26 dB) -> RmGrassStep0 .. / RmHideStep0 .. / RmWetPlankStep0 ..
STEP_COUNT, STEP_LONGEST, STEP_SHORTEST, StepLoud = 6, .22, .1, -20.0
STEP_KINDS = {'grass_walk': 'RmGrassStep', 'hide_walk': 'RmHideStep', 'wet_walk': 'RmWetPlankStep'}


def short_db(y, span=.05):
    k = int(span * SR)
    if len(y) <= k: return db(np.sqrt((y ** 2).mean()))
    return 10 * np.log10(np.convolve(y ** 2, np.ones(k) / k, 'valid').max() + 1e-12)


def steps_in(m, longest):
    hop = int(.005 * SR)
    e = np.array([np.sqrt((m[i:i + hop] ** 2).mean()) for i in range(0, len(m) - hop, hop)])
    d = 20 * np.log10(e + 1e-9)
    floor = np.percentile(d, 20)
    peaks = []
    for i in range(8, len(d) - 1):
        lo, hi = max(0, i - 16), min(len(d), i + 17)
        if d[i] < d[lo:hi].max() or d[i] < floor + 10: continue
        if d[max(0, i - 8):i].min() > d[i] - 6: continue
        if peaks and i - peaks[-1] < 16: continue
        peaks.append(i)
    onsets = []
    for p in peaks:
        j = p
        while j > 0 and d[j - 1] > d[p] - 20 and p - j < 12: j -= 1
        onsets.append(j * hop)
    out = []
    for n, on in enumerate(onsets):
        nxt = onsets[n + 1] if n + 1 < len(onsets) else len(m)
        a = max(0, on - int(.003 * SR))
        b = min(nxt - int(.01 * SR), on + int(longest * SR))
        if b - a < int(.04 * SR): continue
        y = m[a:b].copy()
        f = min(len(y) // 3, int(.04 * SR))
        y[-f:] *= np.linspace(1, 0, f) ** 2
        y[:int(.001 * SR)] *= np.linspace(0, 1, int(.001 * SR))
        out.append((a / SR, y))
    return out


for walk, stem in ({} if ONLY else STEP_KINDS).items():
    cuts = []
    for n in range(1, 13):
        p = os.path.join(S, 'raw', f'{walk}_{n}.mp3')
        if os.path.exists(p): cuts += [(n, t, y) for t, y in steps_in(load_mp3(p), STEP_LONGEST)]
    cuts = [c for c in cuts if len(c[2]) >= STEP_SHORTEST * SR]   # a cut cut short by the next onset is a fragment
    if not cuts: continue
    cuts.sort(key=lambda c: -short_db(c[2]))
    kept = []
    for i, (n, t, y) in enumerate(cuts[:STEP_COUNT]):
        y = y * 10 ** ((StepLoud - short_db(y)) / 20)
        top = np.abs(y).max()
        if top > 10 ** (OneShotPeak / 20): y *= 10 ** (OneShotPeak / 20) / top
        write_wav(os.path.join(OUT, f'{stem}{i}.wav'), y)
        kept.append([f'{walk}_{n}', round(t, 3), round(len(y) / SR, 3), round(short_db(y), 1)])
        print(f"{walk:14s} take {n} at {t:.2f} s -> {stem}{i}.wav  {len(y) / SR:.2f} s  {short_db(y):.1f} dB  meta {meta(f'{stem}{i}')}")
    print(f"{walk:14s} {len(cuts)} steps found in the takes")
    report[walk] = dict(file=stem + '0..', kept=kept, by='numbers')
json.dump(report, open(os.path.join(S, 'report.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
