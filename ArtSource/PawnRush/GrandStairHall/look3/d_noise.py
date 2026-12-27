# One small block of solid noise that repeats: the marble of the stone (clouds, veins, gloss) is reckoned from it in space, so it runs
# on round every corner. 64 x 64 x 64, four independent fields of two octaves each, eight cells to the side.
# python d_noise.py -> out/Hall3_Noise.cfnoise   (int side; RGBA8)
import numpy as np, struct
N=64; CELLS=8; r=np.random.default_rng(11)
def perlin(cells,seed):
    r=np.random.default_rng(seed); perm=r.permutation(4096); h=lambda x,y,z: perm[(perm[(perm[x%cells]+y%cells)%4096]+z%cells)%4096]&15
    t=(np.arange(N)+.5)/N*cells; i=np.floor(t).astype(int); f=t-i; q=f*f*f*(f*(f*6-15)+10); X,Y,Z=np.meshgrid(np.arange(N),np.arange(N),np.arange(N),indexing='ij'); out=0
    def grad(g,x,y,z): u=np.where(g<8,x,y); v=np.where(g<4,y,np.where((g==12)|(g==14),x,z)); return np.where(g&1,-u,u)+np.where(g&2,-v,v)
    for a in(0,1):
        for b in(0,1):
            for c in(0,1):
                w=(q[X] if a else 1-q[X])*(q[Y] if b else 1-q[Y])*(q[Z] if c else 1-q[Z]); out=out+w*grad(h(i[X]+a,i[Y]+b,i[Z]+c),f[X]-a,f[Y]-b,f[Z]-c)
    return out*.982
F=[]
for k in range(4):
    v=(perlin(CELLS,10+k)+.5*perlin(CELLS*2,30+k))/1.5*.5+.5; F.append(v); print('field',k,'mean',v.mean().round(3),'spread',v.std().round(3),'from',v.min().round(3),'to',v.max().round(3))
a=np.stack(F,-1).transpose(2,1,0,3)                                               # z, y, x: x runs fastest
lo,hi=.15,.85; q=np.round(np.clip((a-lo)/(hi-lo),0,1)*255).astype('u1'); open((__import__('os').environ['LOOK3_WORK']+'out/Hall3_Noise.cfnoise'),'wb').write(struct.pack('<i',N)+q.tobytes()); print('written',q.shape)
