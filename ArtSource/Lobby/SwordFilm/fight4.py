# The fourth film: the king's walk, and the bishop's diagonals through him. See fight.py for how to run it; the pictures go to OUT/film3 the same way.
import os, sys
FILM='motion4'; SKIP={'near'}; LIFT=lambda n,t:0
_k=os.path.join(os.path.dirname(os.path.abspath(sys.argv[sys.argv.index('--python')+1])),'kit.py'); exec(compile(open(_k,encoding='utf-8').read(),_k,'exec'))
BOD={'B':Body('Bishop',False),'K':Body('King',True)}
KIN,KCORE=LIGHT['K']; BLUE,BCORE=LIGHT['B']; STEEL=PALE*.6+BCORE*.4; HOT=V(1,.88,.62)
BLOW,SHOVE,STEPS,CUT1,CUT2,OPEN=2.10,2.80,(4.24,4.72,5.20),7.07,8.03,9.02
F=Floor('squares',12.); FC=(-2.,1.)                       # the bishop's squares, on a sheet of the floor round (x, z)
W_=V(.92,.95,1); C_=V(.72,.84,1)
CH=[Chips(1.32,u(.3,1.2,0),u(.6,.5,-.4),7,'b',2.6,seed=3),Chips(BLOW,u(-.6,.05,-.1),u(-.2,1,-.3),12,'oak',3.2,(.02,.07),2),Chips(CUT1,u(.05,1.0,.4),u(.7,.5,-.4),12,'b',4.0,seed=4),Chips(CUT2,u(.2,1.0,-.4),u(-.6,.6,-.4),12,'b',4.0,(.02,.07),5),Chips(OPEN,u(.1,1.2,-.1),u(.7,.6,-.4),16,'b',5.2,(.03,.10),6)]
for i,s in enumerate(STEPS): CH.append(Chips(s,u((.95,.45,0)[i],.05,-.2),u(-.3,1,-.3),12,'oak',3.4,(.03,.08),20+i))
FLASH=[(1.04,u(.2,1.05,0),.8,W_),(1.32,u(.35,1.25,0),.8,W_),(1.58,u(.55,.85,0),.9,W_),(BLOW,u(-.05,1.35,0),1.6,W_),(SHOVE,u(-.35,1.0,0),1.0,W_)]+[(s,u((.95,.45,0)[i],.7,-.4),1.5,V(1,.78,.4)) for i,s in enumerate(STEPS)]+[(5.07,u(-2.6,.9,-.1),.9,V(1,.85,.6)),(CUT1,u(.05,1.05,.3),1.5,C_),(CUT2,u(.2,1.05,-.6),1.7,C_),(OPEN,u(.1,1.1,-.4),2.6,C_)]
RIB=[('B',.90,1.08),('B',1.22,1.36),('B',1.48,1.62),('B',9.46,9.66)]
SWP=[('K',1.92,2.12),('K',2.70,2.84),('K',6.96,7.12),('K',7.88,8.10)]
pos=lambda n:(lambda t:(lambda k:u(k['x'],k['y']+.70,k['z']))(KEYS[n].at(t)))
at4=lambda s:u(*(lambda k:(k['x'],0,k['z']))(KEYS['K'].at(s)))
def crown(t0,c,reach,life,t,eye):                        # King Walk: a crown of light that runs out over the board
    a=(t-t0)/life
    if not 0<=a<1: return
    rad=.45+reach*(1-(1-a)**1.7); f=(1-a)**.9*min(1,a*14); n=16*8; w=np.linspace(0,2*math.pi,n+1); tooth=1-abs((w*16/(2*math.pi))%1*2-1); hgt=(.20+.46*tooth**1.1)*(1-.45*a)
    J=np.array([0,.12,.55,1.]); g=np.array([1.25,.70,.30,0]); D=np.stack([np.cos(w),np.sin(w),0*w],-1); P=np.array(c)[None,None]+rad*D[None]+J[:,None,None]*hgt[None,:,None]*V(0,0,1)+J[:,None,None]*.10*D[None]
    fx.grid(P,(g[:,None,None]*np.ones((1,n+1,1)))*(KIN*1.15+KCORE*.2)*f)
    top=P[-1]
    for q in range(0,n,4): fx.line(top[q],top[q+4],.022,(KCORE*.6+HOT*.7)*1.7*f,eye)      # its edge, from point to point
    for q in range(4,n,8): fx.dot(top[q]+V(0,0,.05),.085,(KCORE+HOT)*1.2*f,eye,0,8)
    fx.ring(np.array(c)+V(0,0,.03),rad,.13,(KIN*1.4+KCORE*.5)*f); fx.ring(np.array(c)+V(0,0,.025),rad*.86,.30,KIN*.5*f)
def boxes(sq):                                           # the bishop's squares: [(x, z, how lit, how bright)]
    out=None
    for cx,cz,k,hot in sq:
        if k<=0: continue
        m=np.maximum(abs(F.x+FC[0]-cx),abs(F.z+FC[1]-cz)); ins=.94*min(1,k)-m
        c=(SILVER*.30+BCORE*.10)*((ins>0)*(.35+.65*np.exp(-np.maximum(ins,0)/.30)))[...,None]*k*hot+(PALE*1.5+BCORE*.5)*(np.exp(-(ins/.035)**2)+.30*np.exp(-abs(ins)/.12))[...,None]*k*hot
        out=c if out is None else out+c
    return out
PATH=[(-7,0),(-5,2),(-3,0),(-1,2),(1,0),(3,2)]; PASS=[6.42,6.62,6.80,6.98,7.16,7.36]; HOME=[(3,2),(1,0),(-1,-2),(-3,0)]; HPASS=[7.80,7.98,8.16,8.40]
def slash(t0,c,way,size,t,eye,life=.34):                 # one clean cut through the air
    a=(t-t0)/life
    if not 0<=a<1: return
    n=near(c,eye,.5); d=np.array(way)/np.linalg.norm(way); L=size*(1-(1-sat(a/.16))**3); q=1-smooth(.25,1,a)
    for m in(-1,1): streak(n,n+d*L*m,.24*q,BLUE*1.5*q,eye,True); streak(n,n+d*L*m,.07*q,(PALE*.7+BCORE*.4)*3.2*q,eye,True)
def draw(t,eye,look):
    eye,look=np.array(eye),np.array(look)
    for v in CHIP.values():
        for o in v: o.hide_render=True
    for c in CH: c.draw(t)
    for i,(x,y,z,k) in enumerate(MOTE): fx.dot(u(x+.25*math.sin(t*.5+i),y+.15*math.sin(t*.7*k+i*2),z),.03*k,V(1,.72,.42)*.24*k,eye,0,6)
    for s,at,rad,seed in((.86,u(-2.05,.03,0),.6,5),(BLOW+.02,u(-.6,.03,0),1.3,6),(2.84,u(-1.0,.03,0),.7,7),(4.86,u(-2.95,.03,0),.7,8),(6.04,u(-6.95,.03,0),1.2,9),(6.44,u(-6.9,.03,0),1.0,10),(7.40,u(3.0,.03,2.0),.9,11),(7.82,u(3.2,.03,2.1),1.0,12),(8.44,u(-3.1,.03,0),1.0,13),(OPEN,u(.05,.03,0),1.7,14)): dust(s,at,rad,seed,t,eye)
    for i,s in enumerate(STEPS): dust(s,at4(s),1.5,30+i,t,eye)
    for n,a,b in RIB: ribbon(n,a,b,t,WHITE,.95)
    for n,a,b in SWP:
        sweep(n,a,b,t,life=.26,cuts=120)
        sparks(a,b,24,lambda s,n=n:(lambda g,d:g+d*1.05)(*grip(n,s)),lambda s,n=n:(lambda p,q:(p-q)/.01)(sum(np.array(x)*w for x,w in zip(grip(n,s),(1,1.05))),sum(np.array(x)*w for x,w in zip(grip(n,s-.01),(1,1.05)))),.16,.6,KIN+KCORE,t,eye,seed=a)
    for i in range(5): clash(*FLASH[i][:3],t,eye,look)
    for s,at,n in((1.04,u(.2,1.05,0),14),(1.32,u(.35,1.25,0),16),(1.58,u(.55,.85,0),18),(BLOW,u(-.05,1.35,0),44),(SHOVE,u(-.35,1.0,0),20)): sparks(s,s+.03,n,at,u(0,.5,-.3),2.6,2.3,V(1,.62,.25),t,eye,seed=s)
    # three thrusts: a thin line of light out along the blade
    for s in(1.04,1.32,1.58):
        a=(t-s+.05)/.22
        if 0<a<1: g,d=grip('B',s); streak(g+d*.2,g+d*(.9+.9*min(1,a*3)),.05*(1-a),STEEL*2.6*(1-a),eye)
    # the king's weight on the lifted blade
    k=smooth(BLOW,BLOW+.05,t)*(1-smooth(2.56,2.66,t))
    if k>0: g,d=grip('B',t); n=near(g+d*.45,eye,.3); f=.8+.2*math.sin(t*90)*math.sin(t*61); fx.dot(n,.15,V(1,.9,.75)*4*k*f,eye); fx.dot(n,.7,V(1,.52,.20)*.7*k*f,eye)
    sparks(BLOW+.04,2.60,110,lambda s:(lambda g,d:g+d*.45)(*grip('B',s)),u(-.5,.35,-.4),3.0,2.2,V(1,.62,.28),t,eye,(.15,.4),.012,seed=8); cracks(u(-.62,0,0),BLOW,t,1.0,KIN,HOT,6,4,.6)
    if SHOVE<t<3.6:
        sparks(2.86,3.22,50,lambda s:u(KEYS['B'].at(s)['x']+.1,.03,-.08+.16*(int(s*999)%2)),u(1,.42,-.15),2.2,.8,V(1,.6,.24),t,eye,(.12,.32),.010,seed=14,floor=0)
        for i in range(12): s=2.86+.034*i; dust(s,u(KEYS['B'].at(s)['x'],.02,0),.30,40+i,t,eye,5,life=.6,rise=.35)
    # King Walk: gold out of the board into the sword, then a crown of light from every step
    x=KEYS['K'].at(t); c=u(x['x'],0,x['z']); big=x['big']; k=smooth(3.36,3.66,t)*(1-smooth(3.92,4.16,t))
    if k>0:
        for wd,al in((1.5,.16),(.8,.24),(.28,.40)): fx.line(c,c+V(0,0,9),wd*k,(KIN*.8+KCORE*.4)*al*k*1.7,eye,1,.25)
        for i in range(3): f=(t*2.6+i/3)%1; fx.ring(c+V(0,0,.03),.35+1.5*(1-f),.06,(KIN+KCORE*.5)*1.4*k*math.sin(f*math.pi))
    g,d=grip('K',t); q=smooth(3.44,3.70,t)*(1-smooth(6.4,7.0,t))
    if q>0: fx.line(g+d*.10,g+d*1.05*big,.15,KIN*1.1*q,eye,.35,1); fx.line(g+d*.10,g+d*1.05*big,.035,KCORE*1.6*q,eye,.3,1)
    a=t-3.68
    if 0<=a<.5: star2(near(g+d*1.05*big,eye,.2),1.4,(1-a/.5)**2,KIN,HOT,eye,look,28,3)
    q=smooth(3.40,3.7,t)*(1-smooth(5.9,6.5,t))           # gold rising round him while he walks
    if q>0:
        for i in range(60): f=(t*(.7+.5*float(hsh(i+.3)))+float(hsh(i+7.7)))%1; w=i*2.4+f*3; rad=(.75-.2*f)*big; fx.dot(c+V(math.cos(w)*rad,math.sin(w)*rad,f*2.7),.034,(KIN+KCORE*.7)*1.8*q*math.sin(f*math.pi),eye,0,6)
    for i,s in enumerate(STEPS):
        c=at4(s); crown(s,c,(5.2,5.4,8.2)[i],(.72,.72,.95)[i],t,eye); cracks(c,s,t,(1.1,1.2,1.7)[i],KIN,HOT,7,11+i,.7); a=t-s
        if 0<=a<.3: star2(near(c+V(0,0,.12),eye,.3),1.0+.2*i,(1-a/.3)**2,KIN,HOT,eye,look,26,s)
        sparks(s,s+.05,40,c+V(0,0,.05),u(-.2,1,-.1),3.2,2.8,KIN*.6+KCORE*.6,t,eye,(.3,.8),.014,seed=20+i,floor=0)
    clash(5.07,u(-2.6,.9,0),1.0,t,eye,look); sparks(5.06,5.12,34,u(-2.65,.9,0),u(-.8,.5,-.3),3.6,2.4,KIN*.6+HOT*.6,t,eye,(.2,.55),seed=26); a=t-5.60
    if 0<=a<.3: star2(near(u(-4.2,.8,0),eye,.3),1.0,(1-a/.3)**2,KIN,HOT,eye,look,24,9)
    # the diagonals: silver squares light one after the other, and go out as he has crossed them
    sq=[]
    for P,e,T0 in((PATH,PASS,6.04),(HOME,HPASS,7.46)):
        for i,((cx,cz),p) in enumerate(zip(P,e)): sq.append((cx,cz,smooth(T0+.055*i,T0+.12+.055*i,t)*(1-smooth(p+.10,p+.34,t)),1+1.6*math.exp(-abs(t-p)*16)+.25*math.sin(t*14)))
    F.show(u(FC[0],.03,FC[1]),boxes(sq))
    for P,e,T0 in((PATH,PASS,6.10),(HOME,HPASS,7.50)):   # the line from square to square
        for i,(a,b) in enumerate(zip(P,P[1:])):
            k=smooth(T0+.055*i,T0+.10+.055*i,t)*(1-smooth(e[i+1],e[i+1]+.12,t))
            if k>0: a=u(a[0],.05,a[1]); b=u(b[0],.05,b[1]); fx.line(a,a+(b-a)*k,.10,BLUE*1.1*k,eye); fx.line(a,a+(b-a)*k,.022,STEEL*2.4*k,eye)
    k=smooth(6.10,6.36,t)*(1-smooth(7.20,7.34,t))+smooth(7.62,7.76,t)*(1-smooth(8.24,8.42,t))
    if k>0: blade('B',t,(BLUE,STEEL),k,eye)
    for a,b in((6.42,7.36),(7.80,8.42)):
        rise(pos('B'),a,b,t,BLUE*1.5,STEEL*1.2,eye,.26,.62)
        if a<t<b+.4:
            sparks(a,b,90,lambda s:(lambda k:u(k['x'],.04,k['z']))(KEYS['B'].at(s)),lambda s:(pos('B')(s-.01)-pos('B')(s+.01))/.02*.12+V(0,0,.8),1.6,.8,STEEL,t,eye,(.14,.36),.011,seed=17+a,floor=0)
            for i in range(22):
                s=a+(b-a)*float(hsh(i+.2)); q=(t-s)/.22
                if 0<=q<1: p=pos('B')(s); v=pos('B')(s+.01)-pos('B')(s-.01); v=v/(np.linalg.norm(v)+1e-6); o=V(0,0,-.5+1.3*float(hsh(i+3.3))); streak(p-v*(1.3+.4*q)+o,p-v*.1+o,.016,(BLUE*.5+PALE*.4)*1.3*(1-q),eye)
    # through him, and through him again
    for s,c,w in((CUT1,u(.05,1.05,.2),1),(CUT2,u(.1,1.05,-.4),-1)):
        a=t-s; X=across(eye,look); Y_=plane(c,eye)[1]; slash(s-.015,c,X*w*.90+Y_*.42,2.3,t,eye)
        if 0<=a<.4: n=near(c,eye,.45); star2(n,1.15,.8*(1-sat(a/.22))**2,BLUE,PALE,eye,look,24,w+5); b=a/.4; vring(n,.2+1.1*(1-(1-b)**2.6),.09*(1-.6*b),BLUE*1.3*(1-b)**2,eye)
        clash(s,c,1.2,t,eye,look); sparks(s,s+.04,50,c,X*w+V(0,0,.4),4.6,2.8,STEEL*.7+HOT*.4,t,eye,(.2,.55),.014,seed=w+5)
    # a breath: two thin lines stand on him; then the X opens
    k=smooth(8.62,8.92,t)*(1-smooth(OPEN,OPEN+.02,t)); c=u(KEYS['K'].at(min(t,OPEN))['x'],1.25,0); n=near(c,eye,.75); X=across(eye,look); Y_=plane(c,eye)[1]
    if k>0:
        for s in(-1,1): d=X*.78*s+Y_*.62; L=.95*k; f=.7+.3*math.sin(t*70); fx.line(n-d*L,n+d*L,.055,BLUE*1.3*k*f,eye); fx.line(n-d*L,n+d*L,.014,PALE*3.0*k*f,eye)
    a=t-OPEN
    if 0<=a<.9:
        k=1-smooth(.16,.80,a); L=2.5*(1-(1-sat(a/.08))**3); th=1-smooth(.12,.8,a)
        for s in(-1,1):
            d=X*.78*s+Y_*.62
            for m in(-1,1): streak(n,n+d*L*m,.46*th,BLUE*1.7*k,eye,True); streak(n,n+d*L*m,.13*th,(PALE*.7+BCORE*.4)*3.6*k,eye,True)
        star2(n,1.5,(1-sat(a/.28))**2,BLUE,PALE,eye,look,34,7)
        for i in range(2):
            b=(a-.08*i)/.6
            if 0<b<1: vring(n,.25+(1.9-.6*i)*(1-(1-b)**2.5),.13*(1-.6*b),(BLUE*1.3+PALE*.15)*(1-b)**2,eye)
        b=a/.6
        if b<1: fx.ring(u(.05,.03,0),.4+3.2*(1-(1-b)**2.5),.14,(BLUE+PALE*.4)*1.2*(1-b)**1.5)
    clash(OPEN,c,1.7,t,eye,look); sparks(OPEN,OPEN+.06,110,c,u(.5,.5,-.2),5.4,4.0,STEEL*.7+HOT*.35,t,eye,(.3,.9),.016,seed=12)
    if OPEN<t<10.8: sparks(OPEN+.05,10.2,120,lambda s:(lambda k:u(k['x']+.5*(float(hsh(s*83))-.5),k['y']+.9+.5*(float(hsh(s*57))-.5),0))(KEYS['K'].at(s)),u(-.4,1,0),.8,.7,KIN*.7+KCORE*.6,t,eye,(.3,.75),.013,seed=13,g=.4)
    k=smooth(9.92,10.04,t)*(1-smooth(10.2,10.55,t))      # the blade upright before him: light up it to the point
    if k>0: g,d=grip('B',t); q=smooth(9.92,10.14,t); fx.line(g+d*.1,g+d*(.1+.95*q),.05,STEEL*1.5*k,eye,.2,1); star2(g+d*(.1+.95*q),.7*k,k,BCORE,PALE,eye,look,16,4)
    k=smooth(9.1,9.8,t)                                  # silver drifting down after it
    if k>0:
        for i in range(44): f=(t*(.16+.20*float(hsh(i+.9)))+float(hsh(i+3.3)))%1; fx.dot(u(-5+6.5*float(hsh(i+1.1))+.2*math.sin(t*1.3+i),2.9*(1-f),-1.2+3.4*float(hsh(i+2.2))),.034,(BCORE*.6+PALE*.7)*.95*k*math.sin(f*math.pi),eye,0,12)
    fx.done()
light('SPOT',U(5,5,7),U(-1,.8,0),'#6f9cff',3600,.5,70); light('SPOT',U(-13,4,6),U(-6,.5,0),'#6f9cff',2600,.5,60); light('SPOT',U(-11,6,-9),U(-6,.4,0),'#ffd9a4',2600,.8,60); light('SPOT',U(1,6.5,-10),U(-.5,.9,0),'#ffd9a4',2800,.8,60)
sc.eevee.motion_blur_steps=12
shoot(lambda f,t:None,draw)
