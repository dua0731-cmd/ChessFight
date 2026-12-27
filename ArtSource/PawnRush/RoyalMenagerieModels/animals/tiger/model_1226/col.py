import sys,numpy as np; sys.path.insert(0,'.'); import OpenImageIO as oi
rd=lambda p:(lambda b:b.get_pixels(oi.FLOAT)[...,:3])(oi.ImageBuf(p))
def cls(a):
    r,g,b=a[...,0],a[...,1],a[...,2]; bg=(abs(r-.68)<.06)&(b>.68); return np.where(bg,0,np.where(r<.55,3,np.where(b>.30,2,1)))
al={1:[],2:[],3:[]}
for v in sys.argv[1].split(','):
    a,b=rd('cold/%s_flat.png'%v),rd('cnew/%s_flat.png'%v); ca,cb=cls(a),cls(b); s=v.ljust(9)
    for k,n in((1,'orange'),(2,'cream'),(3,'dark')):
        m=(ca==k)&(cb==k)
        if m.sum()>400: A,B=np.median(a[m],0),np.median(b[m],0); al[k].append((m.sum(),A,B)); s+=' | %s %s -> %s'%(n,np.round(A*255).astype(int),np.round(B*255).astype(int))
    s+=' | area orange %.0f>%.0f cream %.0f>%.0f dark %.0f>%.0f %%'%sum(((100*(ca==k).sum()/(ca>0).sum(),100*(cb==k).sum()/(cb>0).sum()) for k in(1,2,3)),()); print(s)
for k in al: w=np.array([x[0] for x in al[k]]); print(k,'mean of medians old',np.round(sum(x[0]*x[1] for x in al[k])/w.sum()*255,1),'new',np.round(sum(x[0]*x[2] for x in al[k])/w.sum()*255,1))
