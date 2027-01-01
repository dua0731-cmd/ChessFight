"""Does every part of the rook's sword stand out? Level at each beat of the finished mix against the dip right after it."""
import sys,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from sound import *
from recipe import BEATS
for i in 1,2,3:
    x=load(f'page/rook_{i}.mp3'); t,e=env(x,.01); d=20*np.log10(e/e.max()+1e-9); o=[]
    B=[b+.01+.026 for b in BEATS+(1.15,)]   # .01 s of lead-in + the mp3 coder's own delay
    for n,b in enumerate(B):
        w=(t>b-.045)&(t<b+.045); k=np.argmax(np.where(w,d,-99)); nx=B[n+1] if n<6 else b+.2
        v=d[(t>t[k]+.02)&(t<nx-.02)].min(); o.append(f'{t[k]-.036:.3f} {d[k]:.0f}/{v:.0f}')
    print(i,' | '.join(o))
