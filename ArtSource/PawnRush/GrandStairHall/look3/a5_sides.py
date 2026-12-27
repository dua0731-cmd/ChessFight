# Turns the faces that only show their back and doubles those that show both, by how many pixels of each side the residents' places see.
# python a5_sides.py   (after a3_open, a4_air and "visible ... seen_air.bin") -> hall_raw.npz/.json, tris.bin, seen.bin as b_build wants them
import numpy as np, json
H=__import__('os').environ['LOOK3_WORK']; z=np.load(H+'hall_raw.npz'); A={k:z[k].copy() for k in z.files}; J=json.load(open(H+'hall_raw.json')); mats=J['mats']; objs=np.array(J['objs']); T=len(A['M']); F,B=np.fromfile(H+'seen_air.bin.px',np.uint32).reshape(-1,2).astype('f8').T; assert len(F)==T
P=A['P']; fn=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); ar=np.linalg.norm(fn,axis=1); fn/=ar[:,None]+1e-20; ar/=2; name=np.array(mats)[A['M']]; solid=name=='M3_GlassStone'
turn=(B>=6)&(F<np.maximum(3,.02*B))&(F<3000)&~solid; two=~turn&(B>=40)&(B>.01*F)&~solid
def flipped(v,k): return v[:,::-1]*(-1 if k=='N' else 1) if v.ndim>1 else v
copy={k:flipped(v[two],k) for k,v in A.items()}; copy['P']=copy['P']-fn[two][:,None]*.003
for k in A: A[k][turn]=flipped(A[k][turn],k)
under=mats.index('M3_Under'); FL=np.isin(np.array(mats),['M3_Floor','M3_StepMarble','M3_Carpet','M3_Way','M3_InlayNavy','M3_InlayViolet'])
down=FL[copy['M']]&(-fn[two][:,1]<-.5); copy['M'][down]=under; d2=turn&FL[A['M']]&(-fn[:,1]<-.5); A['M'][d2]=under
R={k:np.concatenate([v,copy[k].astype(v.dtype)]) for k,v in A.items()}; seen=np.concatenate([((F>0)|turn).astype(np.uint8),np.ones(int(two.sum()),np.uint8)])
print('turned',int(turn.sum()),'%.0f m2'%ar[turn].sum(),'doubled',int(two.sum()),'%.0f m2'%ar[two].sum(),'floors seen from below',int(down.sum()+d2.sum()),'seen',int(seen.sum()),'of',len(seen))
for n_,k in(('turned',turn),('doubled',two)):
    a=np.bincount(A['S'][k],ar[k],len(objs)); o=np.argsort(-a)[:30]; print(' ',n_,' | '.join('%s %.0f'%(objs[i],a[i]) for i in o if a[i]>.5))
np.savez(H+'hall_raw_sided.npz',**R); R['P'].astype('f4').tofile(H+'tris_sided.bin'); seen.tofile(H+'seen.bin')
