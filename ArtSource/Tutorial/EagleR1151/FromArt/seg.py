"""The generated wing's own lines on its page: the sheet (arm, coverts, leading feather) and the long feathers under it."""
import sys; sys.path.insert(0,'/tmp/w3')
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd
import page as PG, feathers as FE
M=np.load('/tmp/new/wing_maps.npz'); h=[np.nan_to_num(M['h0'].astype(np.float32),nan=-99),np.nan_to_num(M['h1'].astype(np.float32),nan=-99)]; c=[M['c0'],M['c1']]; n=[M['n0'].astype(np.float32),M['n1'].astype(np.float32)]; mask=M['s0']&M['s1']
for i in (0,1): c[i]=c[i].copy()
low=(h[0]<46)&(h[1]<46)&mask
# (below the arm: the long feathers; the thin rims of the sheet itself opened away)
low=nd.binary_opening(low,iterations=7)
lab,k=nd.label(low); sz=np.bincount(lab.ravel()); sz[0]=0
print([ (i,int(s),tuple(int(x) for x in nd.center_of_mass(lab==i)[::-1])) for i,s in enumerate(sz) if s>800])
F=np.isin(lab,[i for i,s in enumerate(sz) if s>800 and nd.center_of_mass(lab==i)[0]>800]); F=nd.binary_dilation(F,iterations=3)&(np.minimum(h[0],h[1])<50)&mask
sheet=mask&~F
ys=np.arange(2048)[:,None]; X=np.arange(2048)
s2=nd.binary_opening(sheet,iterations=3); top=np.array([np.argmax(s2[:,x]) if s2[:,x].any() else -1 for x in X]); bot=np.array([2047-np.argmax(s2[::-1,x]) if s2[:,x].any() else -1 for x in X])
im=Image.fromarray(np.where(sheet[...,None],c[0],(c[0]*.45+110).astype(np.uint8))); d=ImageDraw.Draw(im)
for x in range(90,1960): d.point((x,int(bot[x])),fill=(0,60,255)); d.point((x,int(bot[x])+1),fill=(0,60,255)); d.point((x,int(top[x])),fill=(0,160,0))
high=nd.binary_opening((h[0]>82)&mask,iterations=2); a=np.array([2047-np.argmax(high[::-1,x]) if high[:,x].any() else -1 for x in X])
for x in range(90,1960):
    if a[x]>0: d.point((x,int(a[x])),fill=(255,0,200)); d.point((x,int(a[x])+1),fill=(255,0,200))
im.crop((60,590,1980,1460)).resize((1440,652)).save('/tmp/new/seg.jpg',quality=88)
np.savez('/tmp/new/seg.npz',sheet=sheet,F=F,top=top,bot=bot,arm=a)
