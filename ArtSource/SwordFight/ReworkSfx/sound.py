"""Shared: load, trim, level and measure a take. AI cannot hear: these numbers only throw out what 승규 has rejected before."""
import numpy as np, miniaudio, wave, io
SR=44100
def load(p):
    d=miniaudio.decode_file(p,output_format=miniaudio.SampleFormat.FLOAT32,nchannels=1,sample_rate=SR)
    return np.array(d.samples,dtype=np.float64)
def env(x,w=.01):
    n=int(w*SR); c=np.cumsum(np.concatenate([[0],x**2])); i=np.arange(0,max(1,len(x)-n),n//2); return i/SR,np.sqrt((c[i+n]-c[i])/n) if len(x)>n else np.array([0.])
def trim(x,db=-38):
    x=x-x.mean(); m=np.abs(x).max()*10**(db/20); k=np.nonzero(np.abs(x)>m)[0]
    return x[max(0,k[0]-int(.003*SR)):k[-1]+int(.02*SR)] if len(k) else x
def fade(x,a=.004,b=.05):
    x=x.copy(); n=min(int(a*SR),len(x)//2); x[:n]*=np.linspace(0,1,n); n=min(int(b*SR),len(x)//2); x[-n:]*=np.linspace(1,0,n)**2; return x
def loud(x):
    n=min(int(.3*SR),len(x)); c=np.cumsum(np.concatenate([[0],x**2])); return 10*np.log10((c[n:]-c[:-n]).max()/n+1e-12)
def level(x,db=-21):
    g=min(8,10**((db-loud(x))/20)); return x*min(g,.98/(np.abs(x).max()*1+1e-9))
def peak(x): t,e=env(x,.02); return t[int(np.argmax(e))]
def tone(x,lo,hi,stand,under,slide,nfft,hop):
    x=np.concatenate([x,np.zeros(nfft+hop)]); w=np.hanning(nfft)
    S=20*np.log10(np.abs(np.fft.rfft(np.array([x[i:i+nfft]*w for i in range(0,len(x)-nfft,hop)]),axis=1))+1e-9)
    f=np.fft.rfftfreq(nfft,1/SR); b=(f>=lo)&(f<=hi); fb=f[b]; top=S.max(); best=cur=0; last=None
    for r in S[:,b]:
        k=int(np.argmax(r)); ok=r[k]-np.median(r)>=stand and r[k]>=top-under
        cur=cur+1 if ok and last and abs(fb[k]-last)/last<=slide else int(ok); last=fb[k] if ok else None; best=max(best,cur)
    return best*hop/SR*1000
def coin(x): return tone(x,1800,12000,20,26,.03,4096,512)
def boing(x): return tone(x,120,1800,18,20,.08,4096,512)
def spec(x):
    P=np.abs(np.fft.rfft(x))**2; f=np.fft.rfftfreq(len(x),1/SR); return 100*P[f<200].sum()/P.sum(), 2**((P[f>50]*np.log2(f[f>50])).sum()/P[f>50].sum())
def wav(x):
    b=io.BytesIO(); w=wave.open(b,'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(x,-1,1)*32767).astype('<i2').tobytes()); w.close(); return b.getvalue()
