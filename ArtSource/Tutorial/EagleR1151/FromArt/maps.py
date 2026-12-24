"""The generated wing laid on its page: from the front and from the back its height, its colour and how its surface lies, at every point (2048 x 2048)."""
import sys; sys.path.insert(0,'/tmp/w3')
import numpy as np, look as LK, quick as K
from PIL import Image
from scipy import ndimage as nd, optimize as op
D='/tmp/new/wing'
def on_page(v,A):
    """GLB points -> page (x, y, z to the front's viewer)."""
    q=np.stack([85+(.5-v[:,2])*1877,608+(v[:,1].max()-v[:,1])*1817,v[:,0]*1877],1); x=q[:,:2]@A[:2,:2].T+A[:2,2]; return np.concatenate([x,q[:,2:]],1)
def render(q,f,uv,n,tex,side,k=1,N=2048):
    """(height, colour, normal, seen) from side 0 (front) or 1 (back), k points a page point."""
    sg=1.0 if side==0 else -1.0; P=np.stack([q[:,0]*k,q[:,1]*k,sg*q[:,2]+4000],1); Z,T,B=np.zeros((N*k,N*k)),np.full((N*k,N*k),-1,np.int32),np.zeros((N*k,N*k,2),np.float32)
    K.raster(P,f,N*k,N*k,Z,T,B,True); s=T>=0; t=T[s]; W=np.stack([B[s][:,0],B[s][:,1],1-B[s].sum(1)],1); H=np.full((N*k,N*k),np.nan,np.float32); H[s]=Z[s]-4000
    tu=(uv[f[t]]*W[...,None]).sum(1); h=tex.shape[0]; x,y=np.clip(tu[:,0]*h-.5,0,h-1.001),np.clip(tu[:,1]*h-.5,0,h-1.001); C=np.zeros((N*k,N*k,3),np.float32); x0,y0=x.astype(int),y.astype(int); ax,ay=(x-x0)[:,None],(y-y0)[:,None]
    C[s]=(tex[y0,x0]*(1-ax)+tex[y0,x0+1]*ax)*(1-ay)+(tex[y0+1,x0]*(1-ax)+tex[y0+1,x0+1]*ax)*ay
    m=(n[f[t]]*W[...,None]).sum(1); m=np.stack([-m[:,2],-m[:,1],m[:,0]],1); Nn=np.zeros((N*k,N*k,3),np.float32); Nn[s]=m/np.linalg.norm(m,axis=1,keepdims=True)*[1,1,sg]
    return H,C,Nn,s
if __name__=='__main__':
    v,f,uv,n=LK.load(D); tex=np.asarray(Image.open(D+'/tex0.jpg').convert('RGB')).astype(np.float32); A=np.eye(3)
    q=on_page(v,A); H,C,Nn,s=render(q,f,uv,n,tex,0)
    pic=np.asarray(Image.open('/tmp/mv/tripo/fan_front.png').convert('RGB')); m=nd.binary_opening((pic.min(2)<228)|((pic.max(2).astype(int)-pic.min(2))>18))
    print('agreement before',(s&m).sum()/(s|m).sum())
    # an affine map of the page that lays the model's outline on the picture's
    d=nd.distance_transform_edt(~m)-nd.distance_transform_edt(m); e=s&~nd.binary_erosion(s); y,x=np.nonzero(e); p=np.stack([x,y],1)[::7].astype(float)
    def cost(a): A=np.array([[1+a[0],a[1],a[2]*100],[a[3],1+a[4],a[5]*100]]); r=p@A[:,:2].T+A[:,2]; return np.minimum(np.abs(nd.map_coordinates(d,[r[:,1],r[:,0]],order=1,mode='nearest')),25).mean()
    r=op.minimize(cost,np.zeros(6),method='Powell',options=dict(maxiter=30)); a=r.x; A=np.array([[1+a[0],a[1],a[2]*100],[a[3],1+a[4],a[5]*100],[0,0,1]]); print(np.round(A,4),cost(np.zeros(6)),r.fun)
    np.save('/tmp/new/wing_affine.npy',A); q=on_page(v,A); out={}
    for side in (0,1):
        H,C,Nn,s=render(q,f,uv,n,tex,side); out[f'h{side}'],out[f'c{side}'],out[f'n{side}'],out[f's{side}']=H,C.astype(np.uint8),Nn.astype(np.float16),s
        if side==0: print('agreement after',(s&m).sum()/(s|m).sum())
    np.savez('/tmp/new/wing_maps.npz',**out)
    h0,h1=out['h0'],out['h1']; t=h0+h1
    for nme,(X,Y) in dict(arm=(560,700),arm_edge=(560,800),covert=(560,950),covert_edge=(560,1020),F5=(1080,1180),F1=(1600,690),F3=(1500,1010),shoulder=(180,760),handtip=(1200,660)).items(): print(nme,'front %.0f back %.0f thick %.0f'%(h0[Y,X],h1[Y,X],t[Y,X]))
    g=lambda h:np.nan_to_num((h-np.nanmin(h))/(np.nanmax(h)-np.nanmin(h)))*255
    I=np.concatenate([g(h0)[580:1460],g(h1)[580:1460]],0).astype(np.uint8); Image.fromarray(I).resize((1400,1203)).save('/tmp/new/wing_h.jpg',quality=88)
