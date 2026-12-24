import numpy as np
from collections import Counter
w=np.load('/tmp/new/wing_made.npz'); v,f,part=w['v'],w['f'],w['part']; r=[]; vol=[]
for i in range(10):
    g=f[part[f[:,0]]==i]; e=np.concatenate([g[:,[0,1]],g[:,[1,2]],g[:,[2,0]]]); c=Counter(map(tuple,e)); r.append(sum(1 for k in c if c[k]!=1 or c.get((k[1],k[0]),0)!=1)); a=v[g]; vol.append(round(np.einsum('ij,ij->i',a[:,0],np.cross(a[:,1],a[:,2])).sum()/6e3))
print('unpaired',r,'volume',vol)
