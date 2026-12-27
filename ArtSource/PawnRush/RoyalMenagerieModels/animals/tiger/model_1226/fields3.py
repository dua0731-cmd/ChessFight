exec(open(__import__('os').path.abspath(__file__).replace(chr(92),'/').rsplit('/',2)[0]+'/'+'model_1226/fields2.py').read().split("eyes=[(")[0])
r,g,bl=C.T; X,Y,Z=V.T; out=dict(np.load(S+'fields.npz'))
ear=np.maximum(gate(np.linalg.norm(V-[.235,-1.23,1.63],axis=1),.20,.16),gate(np.linalg.norm(V-[-.235,-1.34,1.64],axis=1),.20,.16))
out['ear']=ear; out['dark_s']=steady(diff((1-gate(r,.45,.70)),.015)); out['cream_s']=steady(diff(gate(bl,.2,.36),.015))
out['pad']=steady(diff((gate(.30-(r-bl),0,.06)*gate(r,.80,.70)*gate(Z,.06,.04)),.007))
m=np.array((.937,.729,.484),np.float32); wc=gate(r,.80,.86)*gate(bl,.33,.42); qe=diff(np.concatenate([(C-m)*wc[:,None],wc[:,None]],1),.018); out['col_e']=m+qe[:,:3]/(qe[:,3:]+.02)
import sculpt_locks as LK
lk,lg=LK.near(V); vn=np.load(S+'fields0.npz')['vn']; e_=np.clip(lk,-.02,.08)+.05*gate((lg*vn).sum(1),.6,-.2); out['lock']=steady(diff(e_[:,None],.010)[:,0]) if diff(e_[:,None],.010).ndim>1 else steady(diff(e_,.010))
np.savez(S+'fields.npz',**{k:v.astype(np.float32) for k,v in out.items()}); log('saved',(out['pad']>.5).sum())
