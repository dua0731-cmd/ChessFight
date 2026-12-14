# R1028: turns the picked board takes (user 12-08 "둘다 시안 2": raw/P_2.mp3, raw/Q_2.mp3, prompts.md round 6) into the
# game's clips in Assets/Resources/SwordFightUltSfx: UltBoardUnfold.wav (the board opening round the caster's square,
# played once at the key) and UltBoardMark.wav (an enemy's square turning red, played per square a step higher;
# PawnRushSkillFx.SwordLook.cs). Stereo, 16-bit, 44.1 kHz; the lead-in cut to 4 ms before the first sound over 1/16 of the
# peak and the tail after the last over -60 dB; the loudest 0.3 s brought to TARGET dBFS RMS (peaks at most 0.95), a
# little under the common cue's -16 so the night stays on top.
#
#   blender -b --factory-startup --python ArtSource/SwordFight/UltCommonSfx/process_board.py
import aud, os, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
DST = os.path.join(REPO, "Assets", "Resources", "SwordFightUltSfx")
PEAK = 0.95
CLIPS = (("P_2", "UltBoardUnfold", -19.0), ("Q_2", "UltBoardMark", -20.0),
         # Round 7b (user 12-08: "판이 떠오르는 건 2차 자석처럼 착 붙은의 시안 1 ... 제자리로 돌아옴은 2차 ... 쿵 내려 않음의
         # 시안 2"): the floor's tiles lifting at the judgement and settling back (UltShatter).
         ("VB_1", "UltBoardLift", -19.0), ("VC_2", "UltBoardSettle", -19.0),
         # Round 8 (user 12-08 "1 2 3 넣어줘"): the judgement by grade, each capture, the check and the key stamp - take 1 of
         # each until the user picks on the listening page.
         ("H_1", "UltJudgeBrilliant", -18.0), ("I_1", "UltJudgeGreat", -19.0), ("J_1", "UltJudgePlain", -21.0),
         ("L_1", "UltJudgeBad", -20.0), ("K_1", "UltCapture", -21.0), ("M_1", "UltCheck", -20.0),
         ("N_1", "UltKeyStamp", -18.0),
         # Round 9 (user 12-08 "이제 킹 개인 사운드 적용 시키자"): the king's own, take 1 until the user picks.
         ("WA_1", "KingUltRise", -18.0), ("WB_1", "KingUltPull", -21.0), ("WC_1", "KingUltJoin", -20.0),
         ("WD_1", "KingUltMarch", -22.0), ("WE_1", "KingUltMajority", -17.0), ("WF_1", "KingUltFall", -21.0),
         ("WG_2", "KingUltGather", -20.0), ("WH_1", "KingUltWave", -17.0), ("WI_1", "KingUltHit", -19.0),
         ("WK_1", "KingUltShove", -20.0),
         # Round 12 (user 12-09 "퀸 사운드 넣어"): the queen's own (여왕 강림), take 1 until the user picks. The wind is a loop:
         # kept whole, no trim or fades (LOOPS).
         ("XA_1", "QueenUltRise", -18.0), ("XB_1", "QueenUltWind", -24.0), ("XC_1", "QueenUltDive", -18.0),
         ("XD_1", "QueenUltImpact", -16.0), ("XE_1", "QueenUltHit", -19.0), ("XF_1", "QueenUltLift", -21.0),
         ("XG_1", "QueenUltSacrifice", -16.0), ("XH_1", "QueenUltDown", -21.0),
         # R1030 ② 다듬기 7: her hologram (switched on, its hum looping, turning solid again).
         ("XI_1", "QueenUltHolo", -19.0), ("XJ_1", "QueenUltHoloHum", -26.0), ("XK_1", "QueenUltSolid", -20.0),
         # R1028 (user 12-09 "공통작업 밤화면에 오로라도 … 사운드도"): the aurora over every ultimate's night (SwordAurora.cs),
         # take 1 until the user picks; the bed is a loop, kept whole. (Raw takes AUR_* / AUB_*: XA / XB are the queen's.)
         ("AUR_1", "AuroraBloom", -19.0), ("AUB_1", "AuroraBed", -26.0),
         # R1033 ③ (user 12-09 "비숍 사운드 넣어줘 기존에 있는 내려 찍기 사운드도 교체 해주고"): the bishop's own (성검 소환),
         # take 1 until the user picks; the reel is a loop, kept whole.
         ("YA_1", "BishopUltRise", -18.0), ("YB_1", "BishopUltWinch", -20.0), ("YC_1", "BishopUltChain", -21.0),
         ("YD_1", "BishopUltHeave", -20.0), ("YE_1", "BishopUltReel", -24.0), ("YF_1", "BishopUltGate", -19.0),
         ("YG_1", "BishopUltDescend", -20.0), ("YH_1", "BishopUltBlow", -16.0), ("YI_1", "BishopUltDust", -20.0),
         ("YJ_1", "BishopUltDown", -21.0),
         # R1033 ② 다듬기 7 (user 12-09 "사운드 추가해줘", after the blow's particles were made to spread wide): the dust's
         # shock wave racing out, the sparks skidding out over the board, the motes of light scattering, take 1 for now.
         ("YK_1", "BishopUltWave", -19.0), ("YL_1", "BishopUltSkid", -21.0), ("YM_1", "BishopUltScatter", -22.0),
         # R1029 ③ (user 12-09 "룩 궁극기 소리 작업 시작해"): the rook's own (룩앤롤, prompts.md round 16), take 1 until the
         # user picks; the roll is a loop, kept whole.
         ("RRA_1", "RookUltTopple", -17.0), ("RRB_1", "RookUltRoll", -24.0), ("RRC_1", "RookUltJump", -20.0),
         ("RRD_1", "RookUltLand", -17.0), ("RRE_1", "RookUltHit", -19.0), ("RRF_1", "RookUltStrike", -16.0),
         ("RRG_1", "RookUltWall", -18.0), ("RRH_1", "RookUltStand", -20.0),
         # R1038 ③ (user 12-09 "나이트 전용 사운드 넣어줘"): the knight's own (나이트메어, prompts.md round 18), take 1 until
         # the user picks, but for three whose take 1 does not fit the moment: the leap's NMB_1 is 3 s with 0.4 s before
         # it (NMB_3 is the 1 s asked for), the plunge's only take that swells is NMC_2, the miss's NMG_1 - 3 are
         # 3 - 5 s of clattering (NMG_4 is the 1.2 s asked for).
         ("NMA_1", "KnightUltRear", -17.0), ("NMB_3", "KnightUltLeap", -20.0), ("NMC_2", "KnightUltDive", -22.0),
         ("NMD_1", "KnightUltStomp", -19.0), ("NME_1", "KnightUltLand", -17.0), ("NMF_1", "KnightUltFork", -16.0),
         ("NMG_4", "KnightUltMiss", -21.0))
LOOPS = {"QueenUltWind", "QueenUltHoloHum", "AuroraBed", "BishopUltReel", "RookUltRoll"}
# Played backwards and kept whole (its 1 s is the dive's): all four XC takes came out loudest at 0.1 - 0.2 s and dying away
# (a whoosh going past); reversed, XC_1 swells to its loudest at about 0.8 s, just before she lands. The bishop's sword
# coming down the same: all four YG takes came out loudest at the start and dying away; reversed, it swells toward the blow.
REVERSE = {"QueenUltDive", "BishopUltDescend"}
# The clip moved so its loudest 50 ms lands this many seconds in (its lead cut, or silence put before it), so it plays
# from the moment's own start: the winch's landing thud 0.9 s after it starts coming up (PawnRushSkillFx.HolyDescent.cs,
# HdWinchStep), the chain's snap tight 0.25 s after it is thrown (its flight), the sword's swell 3.1 s into the 3.2 s it
# comes down (it is cut at the blow), his landing 0.55 s into his 0.6 s way down, each heave's thunk as the drum's turn
# ends (0.3 s, RagdollPawn.HdReel), the blow's boom right on the blow (most of the swoosh before it cut: the picture's
# plunge and the sword's swell lead into it).
ALIGN = {"BishopUltWinch": 0.9, "BishopUltChain": 0.25, "BishopUltDescend": 3.1, "BishopUltDown": 0.55,
         "BishopUltHeave": 0.3, "BishopUltBlow": 0.04,
         # R1029 ③: the rook's crunch on armour right on the pin (all four RRE takes swell for 0.15-0.25 s first).
         "RookUltHit": 0.06,
         # R1038 ③: the knight's push-off, the iron shoe on the head and the landing's slam right on their moments (the
         # leap's and the landing's take 1 come 0.2 - 0.3 s in).
         "KnightUltLeap": 0.06, "KnightUltStomp": 0.04, "KnightUltLand": 0.05}
# Cut this many seconds after its loudest 50 ms (a 30 ms fade), so it ends on the moment it leads into: the knight's
# plunge, played so it ends as it lands (PawnRushSkillFx.Nightmare.cs, NmGoFx) - NMC_2 swells to 0.63 s and then dies.
CUT_AFTER_LOUD = {"KnightUltDive": 0.06}
# ONLY=<prefix> (environment) makes just the clips whose game name starts with it (the others are left as they are).
ONLY = os.environ.get("ONLY", "")

os.makedirs(DST, exist_ok=True)
for take, name, target in CLIPS:
    if ONLY and not name.startswith(ONLY):
        continue
    sound = aud.Sound(os.path.join(HERE, "raw", take + ".mp3"))
    rate = int(sound.specs[0])
    data = np.asarray(sound.data(), dtype=np.float32)
    if data.ndim == 1:
        data = np.stack([data, data], axis=1)
    data = data[:, :2]
    if name in REVERSE:
        data = data[::-1].copy()
    env = np.abs(data).max(axis=1)
    top = float(env.max())
    first = int(np.argmax(env > top / 16))
    last = int(np.nonzero(env > 10 ** (-60 / 20))[0][-1])
    loop = name in LOOPS
    clip = data.copy() if loop or name in REVERSE else data[max(0, first - int(rate * 0.004)):last + 1].copy()
    if name in ALIGN:
        w50 = int(rate * 0.05)
        loud = int(np.argmax(np.convolve((clip ** 2).mean(axis=1), np.ones(w50) / w50, mode="same")))
        shift = int(rate * ALIGN[name]) - loud
        clip = np.concatenate([np.zeros((shift, 2), np.float32), clip]) if shift > 0 else clip[-shift:].copy()
    if name in CUT_AFTER_LOUD:
        w50 = int(rate * 0.05)
        loud = int(np.argmax(np.convolve((clip ** 2).mean(axis=1), np.ones(w50) / w50, mode="same")))
        clip = clip[:loud + int(rate * CUT_AFTER_LOUD[name])].copy()
    win =min(len(clip), int(rate * 0.3))
    power = np.convolve((clip ** 2).mean(axis=1), np.ones(win) / win, mode="valid")
    rms = float(np.sqrt(power.max()))
    gain = min(10 ** (target / 20) / max(rms, 1e-6), PEAK / float(np.abs(clip).max()))
    clip *= gain
    fi, fo = int(rate * (0.015 if name in ALIGN else 0.002)), min(len(clip), int(rate * 0.03))
    if not loop:
        clip[:fi] *= np.linspace(0, 1, fi)[:, None]
        clip[-fo:] *= np.linspace(1, 0, fo)[:, None]
    with wave.open(os.path.join(DST, name + ".wav"), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes((np.clip(clip, -1, 1) * 32767).astype("<i2").tobytes())
    print("BOARD %-15s %.2f s (take %.2f s), gain %.2f, peak %.2f at %.3f s" % (name, len(clip) / rate, len(data) / rate, gain,
          float(np.abs(clip).max()), int(np.argmax(np.abs(clip).max(axis=1))) / rate))
