"""How loud each clip of the game is heard (K-weighted, the loudest 0.3 s, at its Level and the default effects volume), and how much room its peak has. Run: loudness.py <SwordFightSkillSfx.cs> <clips folder>"""
import sys,os,re,glob; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from sound import *
src=open(sys.argv[1],encoding='utf-8').read(); L=src[src.index('> Level ='):]; L=L[:L.index('};')]; L={a:float(b) for a,b in re.findall(r'\{ "(\w+)", ([\d.]+)f \}',L)}
H=src[src.index('> Hotter ='):]; H=H[:H.index('};')]; H={a:float(b) for a,b in re.findall(r'\{ "(\w+)", ([\d.]+)f \}',H)}
def k(x):
    n=len(x); f=np.fft.rfftfreq(2*n,1/SR); z=np.exp(2j*np.pi*f/SR)
    f1=1500.; g=10**(4/20); shelf=(1+g*(f/f1)**2)/(1+(f/f1)**2); hp=(f/38.)**2/(1+(f/38.)**2)
    return np.fft.irfft(np.fft.rfft(x,2*n)*shelf*hp,2*n)[:n]
NEW=re.compile('Third|Decree|Keep|Moon|Shade|Chain|Crown|Dark'); rows=[]
for p in glob.glob(sys.argv[2]+'/*'):
    n=os.path.basename(p).split('.')[0]
    if p.endswith('.meta') or n not in L: continue
    x=load(p); top=np.abs(x).max(); g=min(8,10**((-21+H.get(n,4 if NEW.search(n) else 0)-loud(x))/20),.98/top); x=x*g*min(1,L[n]*.8)
    rows.append((loud(k(x)),n,L[n],20*np.log10(.98/(top*g))))
for new in (0,1):
    r=sorted(a for a in rows if bool(NEW.search(a[1]))==bool(new)); print('NEW' if new else 'OLD','median %.1f'%np.median([a[0] for a in r]))
    for a in r: print('  %6.1f %-18s level %.2f room %.1f dB'%a)
