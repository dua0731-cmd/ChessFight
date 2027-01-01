"""Numbers of every take (AI cannot hear): length, when the loudest point is, lows, brightness, rings, how many separate hits."""
import sys,glob,os
sys.path.insert(0,os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','ReworkSfx'))
from sound import *
for f in sorted(glob.glob(os.path.dirname(os.path.abspath(__file__))+'/takes/*.mp3'))+[p for p in sys.argv[1:]]:
    x=trim(load(f)); t,e=env(x,.02); top=e.max(); hits=0; low=True
    for v in e:
        if low and v>top*.5: hits+=1; low=False
        elif v<top*.2: low=True
    lo,mid=spec(x); d=np.abs(x); first=np.nonzero(e>top*.3)[0][0]*.01
    print(f"{os.path.basename(f):22s} len{len(x)/SR:5.2f} first{first:5.2f} peak{peak(x):5.2f} low{lo:3.0f}% mid{mid:6.0f} ring{coin(x):5.0f} boing{boing(x):5.0f} hits{hits} half{np.sum(e>top*.25)*.01:.2f} loud{loud(x):.0f}")
