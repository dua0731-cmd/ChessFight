# The light each room gives a resident, as nine harmonics in Unity's order, from the round pictures. blender -b --python roomlight.py
import bpy, json, numpy as np, os
H=__import__('os').environ['LOOK3_WORK']; out=[]
for i in range(len(json.load(open(H+'rooms.json'))['rooms'])):
    im=bpy.data.images.load(H+'out/Hall3_Room%d.exr'%i); im.colorspace_settings.name='Non-Color'; w,h=im.size; a=np.empty(w*h*4,'f4'); im.pixels.foreach_get(a); a=np.minimum(a.reshape(h,w,4)[...,:3],30)
    u=(np.arange(w)+.5)/w; v=(np.arange(h)+.5)/h; az=(u-.5)*2*np.pi; el=(v-.5)*np.pi; EL,AZ=np.meshgrid(el,az,indexing='ij'); FACE=os.environ.get('FACE','z')
    if FACE=='z': x,y,z=np.sin(AZ)*np.cos(EL),np.sin(EL),np.cos(AZ)*np.cos(EL)
    else: x,y,z=np.cos(AZ)*np.cos(EL),np.sin(EL),-np.sin(AZ)*np.cos(EL)
    dw=np.cos(EL)*(np.pi/h)*(2*np.pi/w); I=lambda p: (a*(p*dw)[...,None]).sum((0,1))
    k=[.282095**2*I(np.ones_like(x)),2/3*.488603**2*I(y),2/3*.488603**2*I(z),2/3*.488603**2*I(x),.25*1.092548**2*I(x*y),.25*1.092548**2*I(y*z),.25*.315392**2*I(3*z*z-1),.25*1.092548**2*I(x*z),.25*.546274**2*I(x*x-y*y)]
    out.append(np.array(k)); up=k[0]+k[1]+k[6]*-1-k[8]; dn=k[0]-k[1]-k[6]-k[8]; back=k[0]-k[2]+2*k[6]; print('@@ room',i,'all round',k[0].round(3),'from above',up.round(3),'from below',dn.round(3),'from the south',back.round(3))
json.dump([o.tolist() for o in out],open(H+'roomlight.json','w'))
