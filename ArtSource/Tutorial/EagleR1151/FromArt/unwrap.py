"""Charts for the light bird's skins on the left half of the sheet, the face finer than the rest. low2.npy -> low3.npy (every part with uv at its corners)."""
import sys,time; sys.path[:0]=['/tmp/w3']
import numpy as np, xatlas, sheet2 as S, unbend as U
from bodyset import st
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components as CC
def worth(p,c):
    """How fine the sheet should be at places c of a part."""
    n=p['name']; x,y,z=c.T
    if n=='Head':
        w=1.12+.95*(1-st(.24,.42,np.linalg.norm(c-[0,-.90,.56],axis=1))); inner=np.linalg.norm(c-(U.PIVOT+U.MOVE),axis=1)<.37; return np.where(inner&(z<.30),.12,w)
    if n=='Torso':
        w=np.ones(len(c)); r=np.linalg.norm(c-(U.PIVOT+U.MOVE),axis=1); w=np.where((r<.40)&(z<.42)&(y<-.05),.12,w); return np.where(z<-.62,1.15,w)
    return dict(Ball=.55,Collar=.8,Medal=.9).get(n,1.)*np.ones(len(c))
def charts(p):
    """[(corner uvs in metres, triangles of the part)]"""
    a=xatlas.Atlas(); a.add_mesh(p['v'].astype(np.float32),p['f'].astype(np.uint32),xatlas_normals(p)); co=xatlas.ChartOptions(); co.max_cost=3.2; co.normal_deviation_weight=1.6; co.max_iterations=3; co.roundness_weight=.02; co.straightness_weight=3.; po=xatlas.PackOptions(); po.padding=1; a.generate(co,po); vm,ix,uv=a[0]; uv=uv*[a.width,a.height]/a.texels_per_unit; E=np.concatenate([ix[:,[0,1]],ix[:,[1,2]]]).astype(int); _,l=CC(coo_matrix((np.ones(len(E)),(E[:,0],E[:,1])),(len(vm),len(vm))),False); return ix.astype(int),uv,l[ix[:,0]],vm
def xatlas_normals(p):
    n=np.zeros_like(p['v']); [np.add.at(n[:,k],p['f'].ravel(),p['nn'].reshape(-1,3)[:,k]) for k in range(3)]; return (n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9)).astype(np.float32)
def main():
    t0=time.time(); parts=np.load('/tmp/b/low2.npy',allow_pickle=True); todo=[i for i,p in enumerate(parts) if p['uv'] is None]; made=[]
    for i in todo:
        p=parts[i]; ix,uv,ch,vm=charts(p); assert (vm[ix]==p['f']).all(); c=p['v'][p['f']].mean(1); ar=np.linalg.norm(np.cross(p['v'][p['f'][:,1]]-p['v'][p['f'][:,0]],p['v'][p['f'][:,2]]-p['v'][p['f'][:,0]]),axis=1); w=worth(p,c); k=ch.max()+1; f=np.bincount(ch,w*ar,k)/np.maximum(np.bincount(ch,ar,k),1e-12); 
        # (the vertices of every chart are its own)
        vc=np.zeros(len(uv),int); vc[ix]=ch[:,None]; uv=uv*np.maximum(f[vc],.1)[:,None]; made.append((ix,uv,ch)); print(p['name'],'charts',k,'area',round(ar.sum()/2,2),round(time.time()-t0,1))
    # packed together; a plain rectangle keeps the band free
    def pack(tpu):
        a=xatlas.Atlas()
        for ix,uv,ch in made: a.add_uv_mesh((uv*tpu).astype(np.float32),ix.astype(np.uint32))
        po=xatlas.PackOptions(); po.resolution=S.BODY; po.texels_per_unit=1.; po.padding=5; po.bruteForce=False; po.bilinear=True; po.rotate_charts=True; r=np.array([[0,0],[S.BODY-8,0],[S.BODY-8,S.H-S.BAND-2],[0,S.H-S.BAND-2]],np.float32); a.add_uv_mesh(r,np.array([[0,1,2],[0,2,3]],np.uint32)); a.generate(xatlas.ChartOptions(),po) if False else a.generate(pack_options=po); return a
    lo,hi=300.,1400.; best=None
    for _ in range(9):
        m=(lo*hi)**.5; a=pack(m); ok=a.atlas_count==1 and a.width<=S.BODY and a.height<=S.BODY; print('  texels a metre',round(m),'sheets',a.atlas_count,a.width,a.height,ok,round(time.time()-t0,1))
        if ok: lo,best=m,(m,a)
        else: hi=m
    m,a=best; vm,ix,uv=a[len(made)]; r=uv*[a.width,a.height]; print('density',round(m),'per metre; use',round(a.utilization,3) if hasattr(a,'utilization') else '','the band at',r.min(0).round(1),r.max(0).round(1)); band=(r.min(0),r.max(0))
    W=r.max(0)-r.min(0); flat=W[0]>W[1]; print('band lies',flat)
    out=[]
    for j,i in enumerate(todo):
        vm,ix,uv=a[j]; p=parts[i]; f0=made[j][0]; assert (vm[ix]==f0).all(); px=uv*[a.width,a.height]; q=px[ix]      # corner places in px from one corner of the sheet
        if flat:        # the band to the foot: what lies beyond it moves up
            y0,y1=band[0][1],band[1][1]; h=y1-y0+0; y=q[...,1]; q=np.stack([q[...,0],np.where(y>y1-1,y-(y1-y0)-0,y)],-1)
        else: x0,x1=band[0][0],band[1][0]; raise SystemExit('the band stands: '+str(band))
        p['uv']=np.stack([q[...,0]/S.W,1-q[...,1]/S.H],-1); out.append(q.reshape(-1,2))
    q=np.concatenate(out); print('charts span',q.min(0).round(1),q.max(0).round(1),'band from',S.BAND); np.save('/tmp/b/low3.npy',parts,allow_pickle=True)
    from PIL import Image, ImageDraw
    I=Image.new('RGB',(2048,2048),(255,255,255)); D=ImageDraw.Draw(I)
    for p in parts:
        if p['uv'] is None: continue
        z=p['uv']*[S.W,-S.H]+[0,S.H]
        for t in z: D.polygon([tuple(x) for x in t],outline=(60,60,60) if p['kind']=='skin' else (200,60,40))
    I.resize((1024,1024)).save('/tmp/b/uv.png')
if __name__=='__main__': main()
