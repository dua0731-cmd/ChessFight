import OpenImageIO as oiio, numpy as np, glob
R=[]
for k in range(7):
    im=oiio.ImageBuf((__import__('os').environ['LOOK3_WORK']+'out/Hall3_Room%d.exr')%k); s=im.spec(); a=np.asarray(im.get_pixels(oiio.FLOAT)).reshape(s.height,s.width,-1)[...,:3]; f=s.height//256; a=a[:256*f,:512*f].reshape(256,f,512,f,3).mean((1,3)); R.append(a)
np.save((__import__('os').environ['LOOK3_WORK']+'rooms.npy'),np.stack(R).astype('f4')); print('@@',np.stack(R).shape,np.stack(R).mean((1,2)).round(3).tolist())
