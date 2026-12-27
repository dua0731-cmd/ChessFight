import bpy,sys,numpy as np; S=sys.argv[sys.argv.index('--')+1]
bpy.ops.wm.open_mainfile(filepath=S+'/work/clips_both.blend'); r={}
for n in('Tiger old','Tiger'):
    o=bpy.data.objects[n]; me=o.data; P=np.array([v.co for v in me.vertices]); part=np.zeros(len(me.polygons),int); me.attributes['part'].data.foreach_get('value',part); g=[x.name for x in o.vertex_groups]
    for k in(2,3):
        vs=sorted({v for p in me.polygons if part[p.index]==k for v in p.vertices}); W=[{g[x.group]:round(x.weight,3) for x in me.vertices[v].groups if x.weight>.001} for v in vs]; r[n,k]=(P[vs],W)
for k in(2,3):
    a,b=r['Tiger old',k],r['Tiger',k]; print(k,len(a[0]),len(b[0])); d=np.linalg.norm(a[0][:,None]-b[0][None],axis=2); j=d.argmin(1); print('moved most %.4f, moved at all %d'%(d.min(1).max(),(d.min(1)>1e-5).sum()),'weights unlike',sum(1 for i,q in enumerate(j) if {x for x in a[1][i]}!={x for x in b[1][q]} or max(abs(a[1][i][x]-b[1][q].get(x,0)) for x in a[1][i])>.01))
    lo=a[0][a[0][:,2].argmin()]; print('lowest tooth point old',lo,'new',b[0][b[0][:,2].argmin()])
o,n=[bpy.data.objects[x] for x in('Tiger old','Tiger')]
for z0,z1,nm in((0,.03,'soles'),):
    for (x0,x1,y0,y1,w) in((0,1,-2,-.3,'fl'),(-1,0,-2,-.3,'fr'),(0,1,.3,2,'hl'),(-1,0,.3,2,'hr')):
        q=[]
        for ob in(o,n): P=np.array([v.co for v in ob.data.vertices]); m=(P[:,0]>x0)&(P[:,0]<x1)&(P[:,1]>y0)&(P[:,1]<y1)&(P[:,2]<.25); q+=[P[m,2].min(),P[m,1].min(),P[m,0].min(),P[m,0].max()]
        print(w,'old zmin %.4f front %.3f x %.3f..%.3f'%tuple(q[:4]),'| new %.4f %.3f %.3f..%.3f'%tuple(q[4:]))
for ob in(o,n): P=np.array([v.co for v in ob.data.vertices]); print(ob.name,'box',P.min(0).round(3),P.max(0).round(3))
