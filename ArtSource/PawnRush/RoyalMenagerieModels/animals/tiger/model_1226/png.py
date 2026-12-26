import zlib,struct,numpy as np
def write(path,a):
    a=np.asarray(a); a=(np.clip(a,0,1)*255).astype(np.uint8) if a.dtype!=np.uint8 else a
    if a.ndim==2: a=np.repeat(a[...,None],3,2)
    h,w,c=a.shape; raw=b''.join(b'\0'+a[i].tobytes() for i in range(h)); ck=lambda t,d:struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d))
    open(path,'wb').write(b'\x89PNG\r\n\x1a\n'+ck(b'IHDR',struct.pack('>IIBBBBB',w,h,8,{3:2,4:6}[c],0,0,0))+ck(b'IDAT',zlib.compress(raw,6))+ck(b'IEND',b''))
