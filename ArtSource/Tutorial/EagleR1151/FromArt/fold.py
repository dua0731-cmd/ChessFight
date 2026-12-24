"""The torso's shading where the legs and the tail turn on it: the rest pose has its folds squeezed or stretched, so normals taken there are off in the
poses that are seen. The light torso's normals: a quarter from the rest, three quarters from the art's own stance, turned back. low3.npy -> low3.npy ('nn', 'turn')"""
import sys; sys.path[:0]=['/tmp/w3','/home/user/ChessFight/ArtSource/Tutorial/EagleR1151/Carved']
import numpy as np, low2, rig2 as G, pose2 as P, scene2 as SC
unit=lambda x:x/np.maximum(np.linalg.norm(x,axis=-1,keepdims=True),1e-12)
def main(rest=.25):
    parts=np.load('/tmp/b/low3.npy',allow_pickle=True); p=next(q for q in parts if q['name']=='Torso'); v,f=p['v'],p['f']; w=G.torso(p); b,body,at=SC.stand(); b['tailSpread']=30/7.; b['tailCup']=0; b['tailPitch']=0; fr=P.solve(b,body,at)
    M=np.zeros((len(v),3,3)); T=np.zeros((len(v),3))
    for n,x in w.items(): J,A,Q=fr[n]; M+=x[:,None,None]*A; T+=x[:,None]*(Q-A@J)
    o=np.einsum('pij,pj->pi',M,v)+T
    def points(q): n=np.zeros_like(q); np.add.at(n,f.ravel(),low2.smooth_normals(q,f).reshape(-1,3)); return unit(n)
    n0=points(v); n1=points(o); back=unit(np.einsum('pij,pj->pi',np.linalg.inv(M),n1)); off=np.degrees(np.arccos(np.clip((n0*back).sum(1),-1,1))); print('normals off in the stance, degrees',np.percentile(off,[50,90,99,100]).round(1)); n=unit(n0*rest+back*(1-rest)); n=np.where((off>100)[:,None],n0,n)
    p['n0']=n0; p['nn']=n[f]; p['n1']=n; np.save('/tmp/b/low3.npy',parts,allow_pickle=True)
if __name__=='__main__': main()
