"""The user's pick (2027-01-01: "3번에 합류 소리만 2번"): draft 3's steps, draft 2's joining -> the game's clips. export.py <film> <scratch out> <clip folder>
Loudness as on the page with the game's effects volume at 0.85: the code plays Step/Step2 and Land at up to 1, Troop at up to 1, Join at 1."""
import sys,io,contextlib
with contextlib.redirect_stdout(io.StringIO()): exec(open(__file__.replace('export.py','build.py'),encoding='utf-8').read())
W,J=DRAFTS[2],DRAFTS[1]; to=sys.argv[3]; k=EFFECTS/.85
for name,ps,g in [('KingUltStep',W['step'][0],LV['step']*1.1),('KingUltStep2',W['step'][1],LV['step']*1.1),('KingUltTroop',W['troop'],LV['troop']*1.4),('KingUltLand',W['land'],LV['land']),('KingUltJoin',J['join'],LV['join'])]:
    x=one(ps)*g*k; open(f'{to}/{name}.wav','wb').write(wav(x)); print(name,f'{len(x)/SR:.2f} s peak {np.abs(x).max():.2f} loud {loud(x):.1f}')
