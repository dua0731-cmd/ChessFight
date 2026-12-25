# Cuts a sheet skill-icons.html draws (shot by make-icons.ps1 at twice its size, on a clear background) into one PNG a
# skill, Name being the skill's PawnRushSkillIds constant (the game loads them by that name):
#   white      Assets/Resources/PawnRushSkillIcons/<Name>.png, the white team's (128 px at most in the game)
#   black      .../Black/<Name>.png, the black team's
#   art_white  .../Art/White/<Name>.png, without the frame, for the codex's cards (256 px): only the skills it shows
#   art_black  .../Art/Black/<Name>.png
# A picture new to a folder gets a texture .meta like the loading screen's chess icons' (alpha is transparency), with a
# GUID made from its path so drawing again keeps it.
# R1163: sword_white and sword_black cut sword-icons.html's sheet into Sword Fight's own folder instead,
#   Assets/Resources/SwordFightSkillIcons/<White|Black>/<Name>.png (CodexSkillMedia.SwordFile's names; 256 px in the game).
# Usage: python -I Tools/SkillIcons/slice_icons.py <sheet.png> [white|black|art_white|art_black|sword_white|sword_black]
import hashlib
import os
import re
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pngio  # noqa: E402

ROOT = os.path.normpath(os.path.join(HERE, '..', '..'))
OUT_REL = 'Assets/Resources/PawnRushSkillIcons'
TEMPLATE = os.path.join(ROOT, 'Assets', 'Resources', 'Loading', 'ChessIcons', 'Knight_White.png.meta')
CELL, COLS = 256, 10
SETS = {'white': '', 'black': '/Black', 'art_white': '/Art/White', 'art_black': '/Art/Black'}
SWORD_REL = 'Assets/Resources/SwordFightSkillIcons'
SWORD = {'sword_white': '/White', 'sword_black': '/Black'}
# What the codex shows: the skills of PawnRushLoadout.Confirmed (and the pawn's old step) and Sword Fight's ultimates
# (SwordFightSkills.RushUltOf). One missing here is shown with its framed picture.
ART = {'TwoSteps', 'StepsDiag', 'DiagHit', 'RopePassant', 'JumpStomp', 'BackKick4', 'Neigh', 'PinBeam', 'HolyWater4', 'Sermon',
       'CrossRope', 'Strongman', 'WallBuild', 'Timber', 'GatePig', 'Insolent', 'Procession', 'QueenSac4',
       'Nightmare', 'HolyDescent', 'RookRoll', 'QueenDescent', 'KingWalk'}


def names(page):
    src = open(os.path.join(HERE, page), encoding='utf-8').read()
    return re.findall(r"^\s*(?:def|alias)\('(\w+)'", src, re.M)


def guid(rel):
    return hashlib.md5(('chessfight:' + rel).encode()).hexdigest()


def folder(rel):
    """The folder and its .meta, the ones over it first."""
    path = os.path.join(ROOT, *rel.split('/'))
    if rel not in (OUT_REL, SWORD_REL):
        folder(rel.rsplit('/', 1)[0])
    os.makedirs(path, exist_ok=True)
    if not os.path.exists(path + '.meta'):
        open(path + '.meta', 'w', newline='\n').write(
            f'fileFormatVersion: 2\nguid: {guid(rel)}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n'
            '  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
    return path


def main(sheet, which='white'):
    sword, art = which in SWORD, which.startswith('art')
    rel = SWORD_REL + SWORD[which] if sword else OUT_REL + SETS[which]
    w, h, rows = pngio.read(sheet)
    todo = names('sword-icons.html' if sword else 'skill-icons.html')
    need = ((len(todo) + COLS - 1) // COLS) * CELL
    if w < COLS * CELL or h < need:
        raise SystemExit(f'the sheet is {w}x{h}, {len(todo)} pictures need {COLS * CELL}x{need}')
    out = folder(rel)
    template = open(TEMPLATE, encoding='utf-8', newline='').read()
    drawn = {n for n in todo if not art or n in ART}
    if art and ART - drawn:
        raise SystemExit(f'no such picture: {ART - drawn}')
    for i, name in enumerate(todo):
        if name not in drawn:
            continue
        x0, y0 = (i % COLS) * CELL, (i // COLS) * CELL
        cut = [rows[y0 + y][x0 * 4:(x0 + CELL) * 4] for y in range(CELL)]
        path = os.path.join(out, name + '.png')
        for left in range(9, -1, -1):   # an open Unity holds a picture for a moment while it imports it
            try:
                pngio.write(path, CELL, CELL, cut)
                break
            except OSError:
                if not left:
                    raise
                time.sleep(1)
        meta = path + '.meta'
        if not os.path.exists(meta):
            body = re.sub(r'^guid: \w+', 'guid: ' + guid(rel + '/' + name + '.png'), template, count=1, flags=re.M)
            open(meta, 'w', encoding='utf-8', newline='').write(body.replace('maxTextureSize: 1024', f'maxTextureSize: {256 if art or sword else 128}'))
    left = sorted(f[:-4] for f in os.listdir(out) if f.endswith('.png') and f[:-4] not in drawn)
    print(f'{len(drawn)} pictures in {rel}' + (f'; no longer drawn (left as they are): {", ".join(left)}' if left else ''))


if __name__ == '__main__':
    main(*sys.argv[1:3])
