# The third film: the knight's Nightmare over the rook, and his hind legs at the board's edge. See fight.py for how to run it; the pictures go to OUT/film3 the same way.
import os, sys
FILM='motion3'; SKIP={'near'}; LIFT=lambda n,t:0
_k=os.path.join(os.path.dirname(os.path.abspath(sys.argv[sys.argv.index('--python')+1])),'kit.py'); exec(compile(open(_k,encoding='utf-8').read(),_k,'exec'))
BOD={'N':Body('Knight',False),'R':Body('Rook',True)}
EMB,ECORE=LIGHT['R']; KNG,KCORE=LIGHT['N']; HOT=V(1,.86,.62)
CHOP,STAMP,HEAD,HIT,EDGE,KICK=1.90,3.92,4.66,6.02,7.56,8.34
MOTE=[(random.Random(i).uniform(-6,11),random.Random(i+500).uniform(.1,5),random.Random(i+900).uniform(-3,9),random.Random(i+77).uniform(.5,1.4)) for i in range(150)]
W_=V(.92,.95,1); O_=V(1,.62,.30)
CH=[Chips(CHOP,u(-.85,.05,-.05),u(-.3,1,-.3),14,'oak',3.6,(.03,.09),2),Chips(2.60,u(.35,.95,-.2),u(.6,.5,-.4),8,'b',2.6,seed=3),Chips(HEAD+.01,u(.95,1.35,0),u(0,.7,-.5),12,'b',3.2,(.02,.07),4),Chips(HIT,u(3.0,.8,0),u(1,.6,-.3),10,'w',3.2,seed=5),
    Chips(EDGE,u(7.45,.05,0),u(.4,1,-.3),18,'oak',4.4,(.03,.11),6,-99),Chips(KICK+.01,u(6.0,.9,0),u(1,.5,-.5),16,'b',5.0,(.03,.09),7,-99)]
FLASH=[(1.25,u(.04,1.15,0),1.2,W_),(2.20,u(-.2,1.0,0),.9,W_),(2.60,u(.05,.95,-.1),1.1,W_),(CHOP,u(-.9,.4,-.2),.9,O_),(STAMP,u(-.7,.4,-.2),1.7,O_),(HEAD,u(.95,1.7,-.2),1.5,V(1,.9,.7)),(HIT,u(2.95,.9,0),1.4,O_),(EDGE,u(7.4,.4,-.2),1.2,O_),(KICK,u(5.95,.9,0),2.2,V(1,.85,.6))]
RIB=[('N',1.04,1.27),('N',2.06,2.24),('N',2.36,2.64)]
SWP=[('R',1.72,1.92),('R',2.88,3.10),('R',5.90,6.12),('R',7.36,7.58)]
mid=lambda n:(lambda t:(lambda k:u(k['x'],k['y']+.75,k['z']))(KEYS[n].at(t)))
def tstars(t0,c,n,rad,t,eye,look,life=.7,seed=0,up=.5,air=False):   # four-pointed stars thrown out of a stamp: along the board, or (air) all round
    a=(t-t0)/life
    if not 0<=a<1: return
    X=across(eye,look); Y_=plane(np.array(c),eye)[1]
    for i in range(n):
        h1,h2,h3=[float(hsh(i*3.3+seed+q)) for q in(.1,1.7,2.9)]; w=(i+h1)*2*math.pi/n; d=rad*(.55+.45*h2)*(1-(1-a)**2.6); p=np.array(c)+(X*math.cos(w)*d+Y_*math.sin(w)*d if air else V(math.cos(w)*d,math.sin(w)*d*.7,up*math.sin(min(1,a*1.15)*math.pi)*(.5+h3))); s=(.10+.09*h3)*math.sin(min(1,a*1.02)*math.pi)**.6; r=h2*1.5+a*2.4
        for q in range(4):
            e=X*math.cos(r+q*math.pi/2)+Y_*math.sin(r+q*math.pi/2); streak(p,p+e*s*1.7,s*.42,(KNG*.5+HOT)*2.0*(1-a)**.6,eye,True)
        fx.dot(p,s*1.4,KNG*.9*(1-a),eye,0,10)
def stamp(t0,c,k,t,eye,look):                            # Nightmare's blow: rings, cracks, dust, stars
    a=t-t0
    if 0<=a<.7:
        for i in range(3):
            b=(a-.055*i)/.52
            if 0<b<1: fx.ring(np.array(c)+V(0,0,.02+.01*i),.3+(2.9-.6*i)*k*(1-(1-b)**2.6),.13,(KNG*1.3+KCORE*.5)*(1-b)**1.4)
        star2(near(np.array(c)+V(0,0,.12),eye,.3),1.1*k,(1-sat(a/.26))**2,KNG,HOT,eye,look,26,t0)
def draw(t,eye,look):
    eye,look=np.array(eye),np.array(look)
    for v in CHIP.values():
        for o in v: o.hide_render=True
    for c in CH: c.draw(t)
    for i,(x,y,z,k) in enumerate(MOTE): fx.dot(u(x+.25*math.sin(t*.5+i),y+.15*math.sin(t*.7*k+i*2),z),.03*k,V(1,.72,.42)*.24*k,eye,0,6)
    for s,at,rad,seed in((.86,u(-1.95,.03,0),.7,5),(1.94,u(-1.7,.03,0),.7,6),(CHOP,u(-.9,.03,0),1.2,7),(2.94,u(-.9,.03,0),.9,8),(STAMP,u(-.72,.03,0),2.2,9),(4.32,u(.92,.03,0),1.0,10),(HEAD+.04,u(.95,.03,0),1.7,11),(5.36,u(3.3,.03,0),1.0,12),(5.68,u(.8,.03,0),1.0,13),(EDGE,u(7.4,.03,0),1.5,14),(7.34,u(7.1,.03,0),.7,15),(8.03,u(5.0,.03,0),1.1,16),(KICK,u(5.9,.03,0),1.4,17),(8.81,u(4.95,.03,0),.9,18)): dust(s,at,rad,seed,t,eye)
    for n,a,b in RIB: ribbon(n,a,b,t,WHITE,.95)
    for n,a,b in SWP:
        sweep(n,a,b,t,life=.26,cuts=120)
        sparks(a,b,24,lambda s,n=n:(lambda g,d:g+d*1.05)(*grip(n,s)),lambda s,n=n:(lambda p,q:(p-q)/.01)(sum(np.array(x)*w for x,w in zip(grip(n,s),(1,1.05))),sum(np.array(x)*w for x,w in zip(grip(n,s-.01),(1,1.05)))),.16,.6,EMB+ECORE,t,eye,seed=a)
    for i in(0,1,2): clash(*FLASH[i][:3],t,eye,look)
    for s,at,n in((1.25,u(.04,1.15,0),30),(2.20,u(-.2,1.0,0),16),(2.60,u(.05,.95,-.1),24)): sparks(s,s+.03,n,at,u(0,.5,-.3),2.6,2.3,V(1,.62,.25),t,eye,seed=s)
    # the chop into the board
    cracks(u(-.9,0,0),CHOP,t,.9,EMB,HOT,5,3,.5); clash(CHOP,u(-.9,.12,-.1),.8,t,eye,look); sparks(CHOP,CHOP+.04,34,u(-.9,.06,0),u(-.3,1,-.2),3.2,2.2,EMB*.7+ECORE*.6,t,eye,seed=1,floor=0)
    # Nightmare: his way through the air, the mark where he will come down, the two blows
    for a,b in((2.96,STAMP),(3.99,HEAD),(4.76,5.36)): rise(mid('N'),a,b,t,KNG,KCORE*.8+V(.2,.2,.2),eye,.30,.30)
    for a,b,c in((3.30,STAMP,u(-.72,.035,0)),(4.08,HEAD,None)):
        k=smooth(a,a+.14,t)*(1-smooth(b-.02,b+.02,t))
        if k>0:
            c=c if c is not None else (lambda q:u(q['x'],.035,0))(KEYS['R'].at(t)); q=(t-a)/(b-a); fx.ring(c,.95-.35*q,.05,(AMB*1.6+ACORE*.9)*k); fx.ring(c,(1.9-1.3*q),.09,KNG*.9*k*q)
            for i in range(4): w=i*math.pi/2+math.pi/4+t*1.6; e=V(math.cos(w),math.sin(w),0); fx.line(c+e*(1.25-.45*q),c+e*(.72-.25*q),.05,(AMB+ACORE)*1.2*k,eye,.05,1)
    k=smooth(3.30,3.44,t)*(1-smooth(3.68,3.86,t))        # over the top: light gathers on the blade
    if k>0:
        blade('N',t,LIGHT['N'],k,eye); g,d=grip('N',t); star2(g+d*1.0,.55*k,k*(.8+.2*math.sin(t*40)),KNG,HOT,eye,look,14,2)
        for i in range(26): f=(t*1.5+float(hsh(i+.3)))%1; w=i*2.4; p=mid('N')(t)+V(math.cos(w),math.sin(w)*.5,math.sin(w*1.7)*.8)*(1.3*(1-f)); fx.dot(p,.04,(KNG+KCORE)*1.6*k*math.sin(f*math.pi),eye,0,8)
    stamp(STAMP,u(-.72,.02,0),1.0,t,eye,look); cracks(u(-.72,0,0),STAMP,t,2.1,KNG,HOT,7,5,.75); tstars(STAMP,u(-.72,.1,0),11,1.9,t,eye,look,.8,1)
    sparks(STAMP,STAMP+.05,60,u(-.72,.08,0),u(0,1,-.1),3.6,3.0,KNG*.6+KCORE*.6,t,eye,(.3,.8),.015,seed=2,floor=0)
    a=t-HEAD; c=u(.95,1.50,0)
    if 0<=a<.6: n=near(c,eye,.45); star2(n,1.35,(1-sat(a/.26))**2,KNG,HOT,eye,look,30,3); b=a/.6; vring(n,.25+1.5*(1-(1-b)**2.6),.11*(1-.6*b),KNG*1.4*(1-b)**2,eye)
    clash(HEAD,c,1.1,t,eye,look); stamp(HEAD+.03,u(.95,.02,0),.75,t,eye,look); cracks(u(.95,0,0),HEAD+.03,t,1.3,KNG,HOT,6,9,.6); tstars(HEAD,c,12,1.35,t,eye,look,.7,4,air=True)
    sparks(HEAD,HEAD+.05,50,c,u(0,.7,-.2),3.4,3.2,V(1,.7,.35),t,eye,(.3,.7),.015,seed=3)
    k=smooth(4.86,5.0,t)*(1-smooth(5.42,5.62,t))         # stars round the rook's head
    if k>0:
        r=KEYS['R'].at(t); X=across(eye,look)
        for i in range(5):
            w=t*7+i*2*math.pi/5; p=u(r['x']+.52*math.cos(w),1.62+.05*math.sin(w*2),.40*math.sin(w))
            for q in range(4): e=X*math.cos(q*math.pi/2+t*3)+V(0,0,1)*math.sin(q*math.pi/2+t*3); streak(p,p+e*.15,.042,HOT*2.4*k,eye,True)
            fx.dot(p,.12,KNG*1.0*k,eye,0,10)
    a=(t-5.36)/.45
    if 0<a<1: fx.ring(u(3.3,.03,0),.3+1.1*(1-(1-a)**2.5),.08,(KNG+KCORE*.4)*1.1*(1-a)**1.4)
    # the charged sweep, and his heels dug in to the edge
    for a,b,c in((5.46,6.00,6.24),(6.85,EDGE,7.80)):
        k=smooth(a,a+.22,t)*(1-smooth(b,c,t))
        if k>0: blade('R',t,LIGHT['R'],k,eye)
    sparks(5.50,6.02,60,lambda s:(lambda g,d:g+d*(.2+.8*float(hsh(s*91))))(*grip('R',s)),u(-.4,.3,0),1.5,.9,EMB+ECORE*.6,t,eye,(.25,.6),.013,seed=11,g=.6)
    if 5.7<t<6.3:
        for i in range(14):
            s=5.74+.20*float(hsh(i+.2)); a=(t-s)/.24
            if 0<=a<1: y,z=.15+1.2*float(hsh(i+3.3)),-.7+1.2*float(hsh(i+8.1)); x=KEYS['R'].at(s)['x']; streak(u(x-1.4,y,z),u(x+.2,y,z),.014,(EMB*.4+PALE*.35)*1.1*(1-a),eye)
    a=(t-HIT)/.34
    if 0<=a<1: c=near(u(2.95,.95,0),eye,.4); star2(c,1.1,.75*(1-a)**2.4,EMB,HOT,eye,look,26,2); vring(c,.25+1.4*(1-(1-a)**2.4),.11*(1-.6*a),EMB*1.4*(1-a)**1.8,eye)
    clash(HIT,u(2.95,.95,0),1.1,t,eye,look); sparks(HIT,HIT+.04,46,u(2.95,.9,0),u(1,.3,-.2),5.0,3.0,EMB*.6+V(1,.7,.35)*.6,t,eye,(.25,.7),seed=5,floor=0)
    if HIT<t<7.1:
        sparks(6.06,6.60,90,lambda s:u(KEYS['N'].at(s)['x']-.1,.03,-.08+.16*(int(s*999)%2)),u(-1,.42,-.15),2.6,.8,V(1,.6,.24),t,eye,(.12,.34),.010,seed=14,floor=0)
        for i in range(16): s=6.06+.034*i; dust(s,u(KEYS['N'].at(s)['x'],.02,0),.34,40+i,t,eye,5,life=.6,rise=.35)
    # the rook's last blow on the edge; over it, his way round in light
    a=t-EDGE; c=u(7.4,.05,0)
    if 0<=a<.55:
        star2(near(c+u(0,.1,0),eye,.3),1.0,(1-sat(a/.28))**2,EMB,HOT,eye,look,26,3)
        for i in range(2):
            b=(a-.05*i)/.5
            if 0<b<1: fx.ring(c+V(0,0,.01*i),.25+(1.3-.35*i)*(1-(1-b)**2.6),.11,(EMB*1.3+ECORE*.5)*(1-b)**1.4)
    cracks(u(7.4,0,0),EDGE,t,.8,EMB,HOT,6,7,.8); sparks(EDGE,EDGE+.05,60,c,u(0,1,-.15),4.2,2.8,EMB*.7+ECORE*.6,t,eye,(.35,.9),.016,seed=6,floor=0)
    rise(mid('N'),7.34,8.02,t,KNG*1.2,KCORE+V(.2,.2,.2),eye,.34,.34)
    a=(t-8.03)/.4
    if 0<a<1: fx.ring(u(5.0,.03,0),.3+1.0*(1-(1-a)**2.5),.09,(KNG+KCORE*.4)*1.2*(1-a)**1.4)
    # both hind legs
    k=smooth(8.10,8.30,t)*(1-smooth(8.34,8.44,t))
    if k>0: c=u(5.5,.62,-.1); fx.dot(c,.55,KNG*1.6*k,eye); fx.dot(c,.2,HOT*2.6*k,eye)
    a=t-KICK; c=u(5.98,.92,0)
    if 0<=a<.75:
        n=near(c,eye,.45); star2(n,1.6,.9*(1-sat(a/.28))**2,KNG,HOT,eye,look,36,6)
        for i in range(2):
            b=(a-.08*i)/.6
            if 0<b<1: vring(n,.25+(1.5-.5*i)*(1-(1-b)**2.6),.12*(1-.6*b),(KNG*1.4+KCORE*.2)*(1-b)**2,eye)
        for i in range(26):                              # the blow's wind, the way he goes
            s=KICK+.16*float(hsh(i+.2)); b=(t-s)/.32
            if 0<=b<1: y,z=.2+1.5*float(hsh(i+3.3)),-.8+1.5*float(hsh(i+8.1)); x=6.1+2.6*b+1.2*float(hsh(i+5.1)); streak(u(x-1.7,y,z),u(x,y+.1*b,z),.018,(KNG*.6+PALE*.4)*1.5*(1-b),eye)
    clash(KICK,c,1.6,t,eye,look); tstars(KICK,c,11,1.6,t,eye,look,.7,8,air=True); sparks(KICK,KICK+.05,90,c,u(1,.45,-.1),6.0,3.4,KNG*.6+V(1,.7,.35)*.7,t,eye,(.28,.8),.016,seed=12)
    if KICK<t<10.0: sparks(KICK+.02,9.6,130,lambda s:(lambda k:u(k['x']+.5*(float(hsh(s*83))-.5),k['y']+.8+.5*(float(hsh(s*57))-.5),0))(KEYS['R'].at(s)),u(-.4,1,0),.8,.7,EMB+ECORE*.5,t,eye,(.3,.75),.013,seed=13,g=.4)
    dust(9.86,u(10,DESK,0),2.8,23,t,eye,50,life=1.4,rise=2.0)
    k=smooth(9.62,9.80,t)*(1-smooth(10.0,10.35,t))       # the salute: the light runs up the blade and stands on its point
    if k>0: g,d=grip('N',t); q=smooth(9.62,9.90,t); fx.line(g+d*.1,g+d*(.1+.95*q),.05,(PALE*.7+HOT*.5)*1.5*k,eye,.2,1); star2(g+d*(.1+.95*q),.8*k,k,HGLOW,V(1,.96,.88),eye,look,16,4)
    k=smooth(8.9,9.6,t)
    if k>0:
        for i in range(40): f=(t*(.20+.22*float(hsh(i+.9)))+float(hsh(i+3.3)))%1; fx.dot(u(3.4+5.0*float(hsh(i+1.1))+.2*math.sin(t*1.3+i),2.8*f,-1.2+3.4*float(hsh(i+2.2))),.035,(KNG+KCORE*.5)*1.1*k*math.sin(f*math.pi),eye,0,12)
    fx.done()
light('SPOT',U(-3,5,7),U(2,.8,0),'#6f9cff',3600,.5,70); light('SPOT',U(13,5,6),U(6,1.0,0),'#6f9cff',3400,.5,70); light('SPOT',U(10,6.5,-9),U(5.5,1.2,0),'#ffd9a4',3400,.8,64); light('SPOT',U(0,6,-9),U(0,.8,0),'#ffd9a4',2000,.8,60)
sc.eevee.motion_blur_steps=12
shoot(lambda f,t:None,draw)
