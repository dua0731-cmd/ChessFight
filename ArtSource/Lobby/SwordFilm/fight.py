# R1146: the sword fight behind 소드 파이트's matching card (Assets/StreamingAssets/ModeSwordFights.mp4, ModeSword.jpg), drawn with the game's own pieces and swords.
# motion.py: the times, poses and camera. kit.py: the scene, the effects and the render the films share. fight.py: this one's own (Blender 5.2). motion2.py, fight2.py: the second film, the rook and the bishop. motion3.py, fight3.py: the third, the knight and the rook. motion4.py, fight4.py: the fourth, the bishop and the king (R1170). finish.py: glow, the seamless loop. band.py: the band the card shows. encode.py: the mp4.
# The pictures go to a work folder, not into the repository: set SWORDFILM_OUT (about 2 GB a film), SWORDFILM_OUT2, 3 and 4 to the other films' (band.py).
#   blender -b --factory-startup --python ArtSource/Lobby/SwordFilm/fight.py -- empty film 0-761      all of it; run ranges side by side, "empty look 20" for a small draft
#   each other film into its own folder: fight2.py -- empty film 0-750, fight3.py 0-744, fight4.py 0-730
#   python ArtSource/Lobby/SwordFilm/finish.py (the others, each in its folder: finish.py 2, 3, 4), then band.py: the four as one loop, in the card's band
#   films that stay as they are need not be drawn again: only their ends (film 0-36 and the last 36, finish.py [2] ends), with SWORDFILM_KEEP (band.py)
#   blender -b --factory-startup --python ArtSource/Lobby/SwordFilm/encode.py
import os, sys
FILM='motion'; SKIP=set(); LIFT=lambda n,t:40*max(0,t-9.12)**2 if n=='B' else 0
_k=os.path.join(os.path.dirname(os.path.abspath(sys.argv[sys.argv.index('--python')+1])),'kit.py'); exec(compile(open(_k,encoding='utf-8').read(),_k,'exec'))
BOD={'K':Body('King',False),'N':Body('Knight',True),'B':Body('Bishop',False)}
F1=Floor('fork',7.); F2=Floor('guard',8.)
CH=[Chips(4.62,u(-1.3,.7,0),u(-1,.6,-.3),14,'w',3.6,seed=2),Chips(5.62,u(-8.62,-.42,0),u(-1,.5,-.3),12,'oak',2.8,(.03,.09),3,-99),Chips(7.66,u(-5.7,1.0,0),u(1,.6,-.3),12,'b',3.4,seed=4),Chips(10.2,u(0,.2,-1),u(0,1,-.2),16,'oak',6.5,(.05,.16),5)]
FLASH=[(1.25,u(0,1.35,0),1.0,V(.92,.95,1)),(1.86,u(0,1.0,0),.7,V(.92,.95,1)),(2.36,u(.25,1.0,-.1),.85,V(.92,.95,1)),(2.92,u(.02,1.35,0),1.35,V(.92,.95,1)),(4.62,u(-1.4,.75,0),.9,V(1,.9,.75)),(5.62,u(-8.66,-.42,0),.7,V(1,.78,.5)),(7.62,u(-6.4,1.35,0),1.3,V(1,.85,.55)),(10.2,u(0,.8,-1),3.0,V(.9,.93,1))]
RIB=[('K',1.02,1.26),('N',1.02,1.26),('N',1.64,1.88),('N',2.2,2.4),('N',4.30,4.63),('N',7.40,7.63)]
SWP=[('K',2.02,2.38),('K',2.72,2.93),('N',2.72,2.93),('K',7.64,7.94)]
DUST=[(4.62,(-1.3,.05,0),1.7,5),(6.98,(-7.0,.05,0),1.1,6),(1.05,(-1.5,.03,0),.6,7),(1.05,(1.5,.03,0),.6,8),(3.62,(1.8,.03,0),.9,9),(8.42,(-.3,.05,-1),1.0,10),(10.2,(0,.05,-1),3.6,11),(10.24,(0,.05,-1),2.0,12)]
giant=bpy.data.objects.new('holy',load(SW+'Bishop.fbx',None)[0].copy()); bpy.context.collection.objects.link(giant); giant.scale=(5.2,)*3; giant.rotation_euler=(math.pi,0,.5); giant.visible_shadow=False
# Skill Holo: light only, bright at its edges, a faint body, bands of light running along it
hm=bpy.data.materials.new('holo'); hm.use_nodes=True; n=hm.node_tree; n.nodes.clear(); o=n.nodes.new('ShaderNodeOutputMaterial'); e=n.nodes.new('ShaderNodeEmission'); tr=n.nodes.new('ShaderNodeBsdfTransparent'); ad=n.nodes.new('ShaderNodeAddShader'); lw=n.nodes.new('ShaderNodeLayerWeight'); lw.inputs[0].default_value=.5; ge=n.nodes.new('ShaderNodeNewGeometry'); sp=n.nodes.new('ShaderNodeSeparateXYZ'); n.links.new(ge.outputs['Position'],sp.inputs[0])
def M(op,a,b=None):
    x=n.nodes.new('ShaderNodeMath'); x.operation=op
    for i,k in enumerate((a,b)):
        if k is None: continue
        if isinstance(k,(int,float)): x.inputs[i].default_value=k
        else: n.links.new(k,x.inputs[i])
    return x.outputs[0]
bt=n.nodes.new('ShaderNodeValue'); band=M('POWER',M('MAXIMUM',M('ADD',M('MULTIPLY',M('SINE',M('SUBTRACT',M('MULTIPLY',sp.outputs[2],7.5),bt.outputs[0])),.5),.5),0),6)
hk=n.nodes.new('ShaderNodeValue'); st=M('MULTIPLY',M('ADD',M('ADD',M('MULTIPLY',M('POWER',lw.outputs['Facing'],1.6),2.4),.30),M('MULTIPLY',band,.7)),hk.outputs[0]); e.inputs[0].default_value=(*(SILVER*.65+PALE*.35),1); n.links.new(st,e.inputs[1]); n.links.new(e.outputs[0],ad.inputs[0]); n.links.new(tr.outputs[0],ad.inputs[1]); n.links.new(ad.outputs[0],o.inputs[0]); tr.inputs[0].default_value=(.72,.74,.78,1); hm.surface_render_method='BLENDED'
giant.data.materials.clear(); giant.data.materials.append(hm)
def holy(t): return 11.5-3.1*smooth(9.35,9.85,t)+.45*smooth(9.88,10.05,t)-4.55*max(0,(t-10.05)/.15)**2 if t<10.2 else 4.3+.05*math.sin((t-10.2)*90)*math.exp(-(t-10.2)*7)
def cracks(c,t0,t):                                          # four glowing cracks out along the diagonals
    a=t-t0
    if a<0: return
    r=random.Random(3); reach=4.6*(1-(1-sat(a/.14))**2); heat=(1-.55*sat(a/.5))*(1-smooth(.3,1.0,a))
    for q in range(4):
        for br in range(3):
            w=math.pi/4+q*math.pi/2+(0,.32,-.28)[br]; p=np.array(c)+V(0,0,.03); L=reach*(1,.55,.45)[br]; m=int(14*(1,.55,.45)[br]); jit=[r.uniform(-.2,.2) for _ in range(m)]
            for i in range(m):
                d=w+jit[i]; k=p+V(math.cos(d),math.sin(d),0)*4.6/14
                if np.hypot(*(k-c)[:2])<L*1.02: th=.10*(1-i/m)+.02; fx.line(p,k,th*2.4,V(1,.3,.05)*1.2*heat,p+V(0,0,5)); fx.line(p,k,th,(PALE*.7+HGOLD*.5)*3*heat,p+V(0,0,5))
                p=k
def effects(t,eye,look):
    eye,look=np.array(eye),np.array(look)
    for v in CHIP.values():
        for o in v: o.hide_render=True
    for c in CH: c.draw(t)
    for i,(x,y,z,k) in enumerate(MOTE): fx.dot(u(x+.25*math.sin(t*.5+i),y+.15*math.sin(t*.7*k+i*2),z),.03*k,V(1,.72,.42)*.24*k,eye,0,6)
    for s,at,rad,seed in DUST:
        a=(t-s)/.8
        if 0<=a<1:
            r=random.Random(seed)
            for i in range(26): w=r.uniform(0,6.28); d=r.uniform(.5,1)*rad*(1-(1-a)**3); h=.34*(1-a)**1.5; fx.dot(u(at[0]+math.cos(w)*d,at[1]+.10+.22*a*r.random(),at[2]+math.sin(w)*d),.13+.40*a*rad**.5,V(.62,.50,.38)*h*.8,eye,h,10)
    for n,a,b in RIB: ribbon(n,a,b,t,BLACK if n=='N' else WHITE,.92 if n=='N' else .95)
    for n,a,b in SWP: sweep(n,a,b,t)
    for i in(0,1,2,3): clash(FLASH[i][0],FLASH[i][1],FLASH[i][2],t,eye,look)
    for n,a,b in SWP:                                        # the point's few sparks, in the piece's light
        for i in range(12):
            s0=a+(b-a)*(i+.5)/12; q=t-s0; L=.22+.2*hsh(i*3.1+a)
            if 0<=q<L: g,d=grip(n,s0); g2,d2=grip(n,s0-.01); v=((g+d*1.1)-(g2+d2*1.1))/.01*.18+V(hsh(i+1.)-.5,hsh(i+2.)-.5,hsh(i+3.))*1.2; f=lambda q:g+d*1.1+v*(1-math.exp(-1.6*q))/1.6-V(0,0,.55*q*q*9.8*.5); fx.line(f(max(0,q-.045)),f(q),.016,(LIGHT[n][0]+LIGHT[n][1])*1.3*(1-q/L),eye,.001,1)
    # the fork, drawn out from the square it lands on (F_Fork)
    a=t-4.62; F1.show(u(-1.05,.03,0),fork(F1.x,F1.z,smooth(0,.07,a),smooth(.05,.12,a),smooth(.10,.15,a),1,(6,),3)*(1+1.2*math.exp(-a*14))*(1-smooth(.42,.62,a)) if 0<=a<.62 else None)
    clash(4.62,u(-1.35,.8,0),.4,t,eye,look); bite(4.62,u(-1.35,.85,0),u(-.7,-.9,0),t,eye)
    # the king: the sword into the wall, the spring off it, the landing's rings
    star(5.62,u(-8.68,-.42,0),.55,t,eye,look)
    if 6.22<t<6.7:
        k=smooth(6.22,6.32,t)*(1-smooth(6.42,6.7,t)); x=KEYS['K'].at(t); p=u(x['x'],x['y'],0); m=u(-8.8,-1.7,0)*.3+p*.7; fx.line(u(-8.8,-1.9,0),m,.17,GOLD*.9*k,eye,.05,1); fx.line(m,p,.17,GOLD*.9*k,eye,1,.001); fx.line(u(-8.8,-1.6,0),m,.035,GCORE*1.8*k,eye,.05,1); fx.line(m,p,.035,GCORE*1.8*k,eye,1,.001)
    if 6.98<t<7.6:
        for i,R0 in enumerate((.36,.58,.80,.98)):
            a=(t-6.98-.045*i)/.5
            if 0<a<1: q=(1-(1-sat(a*2.2))**3); fx.ring(u(-7,.035+.005*i,0),R0*(.35+.65*q)*1.15,.045,(GOLD+GCORE*.6)*1.9*(1-a)**1.3); fx.ring(u(-7,.03,0),R0*(.35+.65*q)*1.15,.17,GOLD*.55*(1-a))
    # his guard: the square he stands on, then the counter's eight squares
    if 7.36<t<8.15:
        own=t<7.66; g=(F2.x>-1.04)[...,None]*guard(F2.x,F2.z,.5+.6*smooth(7.36,7.46,t) if own else .5+1.5*(1-(1-sat((t-7.66)/.16))**2),own,t*5); F2.show(u(-7,.03,0),g*(2.0*(1+1.5*math.exp(-abs(t-7.64)*18))*(1-smooth(7.85,8.15,t))))
    elif t>9.0:                                              # the four middle squares burn red
        x,z=F2.x,F2.z; q=(np.maximum(abs(x),abs(z))<2); ins=np.minimum(np.minimum(abs(x),abs(2-abs(x))),np.minimum(abs(z),abs(2-abs(z)))); k=smooth(9.0,9.35,t)*(.8+.2*math.sin(t*22))*(1-smooth(10.2,10.3,t)); F2.show(u(0,.03,-1),BURN*3.2*(q*(.12+1.5*np.exp(-ins/.05)+.35*np.exp(-ins/.25))*k)[...,None])
    else: F2.show(None,None)
    star(7.62,u(-6.4,1.35,0),1.0,t,eye,look,.24); clash(7.62,u(-6.4,1.35,0),.9,t,eye,look); bite(7.70,u(-5.75,1.0,0),u(1,.25,0),t,eye)
    # the holy sword: silver motes up round him, gold chains, the light, the hologram, the blow
    if 8.62<t:
        b=KEYS['B'].at(t); c=u(b['x'],b['y'],b['z']); k=smooth(8.62,8.9,t)*(1-smooth(9.9,10.3,t))
        for i in range(46): f=(t*(.8+.5*hsh(i+.3))+hsh(i+7.7))%1; w=i*2.4+f*5.5; rad=.62-.25*f; p=c+V(math.cos(w)*rad,math.sin(w)*rad,f*2.3); fx.dot(p,.035,PALE*2.6*k*math.sin(f*math.pi),eye,0,6)
        if 9.1<t<9.75: g,d=grip('B',t); h=40*(t-9.12)**2 if t>9.12 else 0; fx.line(g+V(0,0,.2),g+V(0,0,.6+h),.06,PALE*2.2*(1-smooth(9.45,9.75,t)),eye,.05,1)
        kn=KEYS['N'].at(t); body=u(kn['x'],kn['y']+.75,kn['z']); C0=u(0,.03,-1); g=smooth(9.02,9.34,t)*(1-smooth(10.19,10.22,t))
        if g>0:
            fx.ring(body,.33,.03,HGOLD*1.6*g); fx.ring(body-V(0,0,.18),.36,.03,HGOLD*1.6*g); fx.ring(body+V(0,0,.17),.29,.03,HGOLD*1.6*g)
            for i in range(4):
                a=math.pi/4+i*math.pi/2; p=C0+V(math.cos(a),math.sin(a),0)*2.83; q=body+V(math.cos(a),math.sin(a),0)*.30; L=22; sag=.5*(1-.85*smooth(9.34,9.5,t)); f=lambda w:p+(q-p)*w+V(0,0,sag*math.sin(math.pi*w)); run=(t*2.2)%1
                for j in range(int(L*g)):
                    m=f((j+.5)/L); o=f((j+1)/L)-f(j/L); T=o/np.linalg.norm(o); S1=np.cross(T,V(0,0,1)); S1/=np.linalg.norm(S1); S1=S1 if j%2 else np.cross(T,S1); h=.115; w=np.linspace(0,2*math.pi,15); hot=1+2.2*math.exp(-abs((j/L-run))*9)
                    pts=m+T*np.cos(w)[:,None]*h+S1*np.sin(w)[:,None]*.055
                    fc=HGOLD*(.35+.75*sat(np.sin(w+1.1)))[:,None]*hot
                    for a0,a1,col in zip(pts,pts[1:],fc): fx.line(a0,a1,.017,col,eye)
        s=smooth(9.25,9.7,t)
        for wd,al in((1.5,.13),(.9,.16),(.35,.22)): fx.line(u(0,15,-1),u(0,.05,-1),wd,PALE*al*s*1.6*(1+2.0*math.exp(-abs(t-10.24)*7))*(1-smooth(10.28,11.15,t)),eye,1,.55)
        for i in range(40): f=(t*(.35+.3*hsh(i+.9))+hsh(i+3.3))%1; w=i*2.1; fx.dot(u(math.cos(w)*1.1*hsh(i+1.),6-6*f,-1+math.sin(w)*1.1*hsh(i+1.)),.035,PALE*1.8*s*(1-smooth(10.4,11.2,t))*math.sin(f*math.pi),eye,0,6)
        if t>10.2:
            cracks(C0,10.2,t); clash(10.2,u(0,1.0,-1),2.6,t,eye,look)
            for i in range(2):
                a=(t-10.2-.07*i)/.5
                if 0<a<1: fx.ring(C0+V(0,0,.04),.5+7.5*(1-(1-a)**2.5),.8,PALE*1.1*(1-a)**1.5)
    fx.done()
light('SPOT',U(5,5,7),U(-1,.8,0),'#6f9cff',3600,.5,70); light('SPOT',U(-13,4,6),U(-6,.5,0),'#6f9cff',2600,.5,60); light('SPOT',U(-11,6,-9),U(-6,.4,0),'#ffd9a4',2600,.8,60)
hl=bpy.data.lights.new('holy','SPOT'); hl.color=PALE; hl.spot_size=.45; hl.spot_blend=.8; hl.shadow_soft_size=.4; hlo=bpy.data.objects.new('holyl',hl); hlo.location=U(0,16,-1); bpy.context.collection.objects.link(hlo)
def keyed(f,t): giant.location=U(0,holy(t),0); giant.keyframe_insert('location',frame=f)
def draw(t,eye,look): giant.hide_render=not 9.32<t; effects(t,eye,look); bt.outputs[0].default_value=t*9; hk.outputs[0].default_value=.42*smooth(9.32,9.6,t)*(1+1.4*math.exp(-abs(t-10.22)*8)); hl.energy=26000*smooth(9.25,9.7,t)*(1+1.2*math.exp(-abs(t-10.24)*7))
shoot(keyed,draw)
