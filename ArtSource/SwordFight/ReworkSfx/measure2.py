"""One line a take: envelope sketch over its own length (0-9, 6 dB a step), peak time, loudness, low share, bright centre, long rings."""
import sys,glob,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from sound import *
from concurrent.futures import ProcessPoolExecutor
def line(p):
    r=load(p); x=trim(r,-34); lo,ce=spec(x); c=coin(x); n=24; k=len(x)/n
    e=np.array([np.sqrt((x[int(i*k):int((i+1)*k)]**2).mean()) for i in range(n)]); s=''.join(str(max(0,int(9+20*np.log10(v/e.max()+1e-9)/4))) for v in e)
    return f"{os.path.basename(p)[:-4]:6s}{len(x)/SR:5.2f}s pk{peak(x):5.2f} raw{loud(r):6.1f} low{lo:4.0f} mid{ce:6.0f} ring{c:5.0f} {'CLIP ' if (np.abs(r)>.995).mean()>.002 else ''}|{s}|"
if __name__=='__main__':
    with ProcessPoolExecutor(6) as ex: print('\n'.join(ex.map(line,sorted(sum((glob.glob(a) for a in sys.argv[1:]),[])))))
