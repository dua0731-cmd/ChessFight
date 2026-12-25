# Builds the page where the takes are heard and picked: page.html filled in, with its sounds and pictures beside it.
#   python -I page.py <this folder> <picked folder> <out folder> [--now <folder of the game's present sounds>] [--pictures <folder>] [--only a,b]
# <picked folder> is pick.py's (its WAVs and report.json). The page belongs on a private artifact: wardrobe pictures and unpicked
# takes do not go into this public repository. Sounds are made equally loud here so that they can be compared; the game's own
# loudness is in sounds.json (level_db).
import argparse, json, os, shutil, wave
import numpy as np, soundfile
from scipy.signal import resample_poly

SHOT, LOOP, TOP = -13.0, -23.0, 10 ** (-1 / 20)      # dBFS: loudest 100 ms of a one-shot, RMS of a loop, highest peak
TITLES = {
    'RrCraneUp': ('기중기 쇠사슬', '기중기가 돌 룩을 매달아 올리는 2.4초', 'ChainHoist0'),
    'RrTowerRoll': ('공성탑 바퀴', '공성탑이 벽으로 굴러오는 내내', 'sfx_cart_roll'),
    'RrRookSlide': ('미끄러지는 돌 룩', '돌 룩이 체스판 한 줄을 밀고 가는 내내', 'sfx_stone_drag'),
    'RrLidOpen': ('함정문 열림', '발밑 함정문이 아래로 떨어지는 순간', 'KsLidOpen'),
    'RrLidShut': ('함정문 닫힘', '함정문이 도로 올라와 닫히는 순간', 'KsLidShut'),
    'RrBannerSnap': ('큰 깃발', '왕의 깃발이 부풀어 매달린 폰을 튕겨 내는 순간', 'KsFlagSnap'),
    'RrWallWind': ('성벽 위 바람', '성벽 위에 있는 내내', 'KsRoofWind'),
    'RwIronHiss': ('다리미 증기', '다리미가 떠나기 0.5초 전의 신호음', None),
    'RwShearShut': ('거대한 가위', '재단 가위가 다 닫히는 순간', None),
    'RwPuffShort': ('향수 뿌리기', '메이드가 향수를 뿜는 1초', None),
    'RwTrunkSlam': ('트렁크 뚜껑', '큰 트렁크가 쾅 닫히는 순간', None),
    'RwTrunkCreak': ('트렁크 경첩', '뚜껑이 닫히기 1.5초 전의 신호음', None),
    'RwCrownChain': ('왕관 쇠사슬', '왕관이 떨어지기 1초 전의 신호음', None),
    'RwEarringRise': ('귀걸이 보석', '귀걸이가 빨라지기 1초 전의 신호음', None),
}
MAPS = [('rampart', '룩 성벽길'), ('wardrobe', '옷방')]


def level(y, sr, loop):
    if loop: g = 10 ** (LOOP / 20) / max(np.sqrt((y * y).mean()), 1e-9)
    else:
        n = min(len(y), int(sr * .1))
        c = np.concatenate([[0.0], np.cumsum(y * y)])
        g = 10 ** (SHOT / 20) / max(np.sqrt((c[n:] - c[:-n]).max() / n), 1e-9)
    y = y * g
    return y * min(1.0, TOP / max(np.abs(y).max(), 1e-9))


def peaks(y, n=240):
    e = np.linspace(0, len(y), n + 1).astype(int)
    v = np.array([np.abs(y[a:max(b, a + 1)]).max() for a, b in zip(e, e[1:])])
    return [int(round(100 * p)) for p in v / max(v.max(), 1e-9)]


def main():
    a = argparse.ArgumentParser()
    a.add_argument('here'); a.add_argument('picked'); a.add_argument('out')
    a.add_argument('--now'); a.add_argument('--pictures'); a.add_argument('--only', default='')
    o = a.parse_args()
    with open(os.path.join(o.here, 'sounds.json'), encoding='utf-8') as f: table = json.load(f)
    with open(os.path.join(o.picked, 'report.json'), encoding='utf-8') as f: report = json.load(f)
    order = [n for n in o.only.split(',') if n] or table['sets']['samples']
    sounds = {s['name']: s for s in table['sounds']}
    for d in ('s', 'p'): os.makedirs(os.path.join(o.out, d), exist_ok=True)

    def clip(path, name, n, loop):
        y, sr = soundfile.read(path)
        if y.ndim > 1: y = y.mean(1)
        if sr != 48000: y = resample_poly(y, 48000, sr)
        y = level(y, 48000, loop)
        file = f's/{name}.wav'
        with wave.open(os.path.join(o.out, file), 'wb') as w:
            w.setnchannels(1); w.setsampwidth(2); w.setframerate(48000)
            w.writeframes((y * 32767).round().astype('<i2').tobytes())
        return dict(n=n, file=file, peaks=peaks(y))

    maps = []
    for key, title in MAPS:
        cards = []
        for name in order:
            if name not in report or sounds[name]['map'] != key: continue
            loop, (label, when, now) = sounds[name]['loop'], TITLES[name]
            clips = [clip(os.path.join(o.now, now + '.wav'), 'now_' + now, 0, loop)] if o.now and now else []
            clips += [clip(os.path.join(o.picked, r['file']), f'{name}_{i}', i, loop) for i, r in enumerate(report[name]['best'], 1)]
            card = dict(name=name, title=label, when=when, loop=loop, clips=clips)
            picture = os.path.join(o.pictures or '', name + '.jpg')
            if os.path.exists(picture):
                shutil.copyfile(picture, os.path.join(o.out, 'p', name + '.jpg'))
                card['picture'] = f'p/{name}.jpg'
            cards.append(card)
        if cards: maps.append(dict(id=key, title=title, sounds=cards))
    with open(os.path.join(o.here, 'page.html'), encoding='utf-8') as f: page = f.read()
    data = json.dumps(maps, ensure_ascii=False, separators=(',', ':')).replace('<', '\\u003c')
    with open(os.path.join(o.out, 'index.html'), 'w', encoding='utf-8') as f: f.write(page.replace('/*DATA*/', data))
    print(sum(len(m['sounds']) for m in maps), 'sounds,', sum(len(s['clips']) for m in maps for s in m['sounds']), 'clips')


if __name__ == '__main__': main()
