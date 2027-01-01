"""Short hits only: where each separate knock sits (s from the trimmed start), its level against the loudest and how fast it dies (ms to -20 dB)."""
import sys,glob,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from sound import *
for p in sorted(sum((glob.glob(a) for a in sys.argv[1:]),[])):
    x=trim(load(p),-34); t,e=env(x,.006); d=20*np.log10(e/e.max()+1e-9); o=[]
    for i in range(1,len(d)-1):
        if d[i]>-14 and d[i]>=d[max(0,i-9):i+10].max() and (not o or t[i]-o[-1][0]>.03):
            j=i
            while j<len(d)-1 and d[j]>d[i]-20: j+=1
            o.append((t[i],d[i],(t[j]-t[i])*1000))
    print(os.path.basename(p)[:-4],f'{len(x)/SR:.2f}s',' '.join(f'{a:.3f}({b:.0f},{c:.0f}ms)' for a,b,c in o))
