# Paints the skies of the Tracks with generated scenery. Seeded, so the same files come back.
# pip install numpy pillow; python3 Tools/sky/paint_skies.py Assets/_Project/Art/Sky
import sys,numpy as np
from PIL import Image
out=sys.argv[1]
def hexc(h):return np.array([int(h[i:i+2],16) for i in(0,2,4)],float)/255
lin=lambda c:np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4)
srgb=lambda c:np.where(c<=.0031308,c*12.92,1.055*np.clip(c,0,None)**(1/2.4)-.055)
def noise(x,y,seed):
    r=np.random.default_rng(seed).random((256,256));xi=np.floor(x).astype(int);yi=np.floor(y).astype(int);fx=x-xi;fy=y-yi
    fx=fx*fx*(3-2*fx);fy=fy*fy*(3-2*fy);g=lambda a,b:r[b%256,a%256]
    return (g(xi,yi)*(1-fx)+g(xi+1,yi)*fx)*(1-fy)+(g(xi,yi+1)*(1-fx)+g(xi+1,yi+1)*fx)*fy
def fbm(x,y,seed,o=6):return sum(noise(x*2**i,y*2**i,seed+i)*.5**(i+1) for i in range(o))
def sky(name,W,stops,ground,sunel,suncol,glow,disc,cloud=None,stars=0,seed=1):
    H=W//2;v=(np.arange(H)+.5)/H;el=(.5-v)*np.pi;u=(np.arange(W)+.5)/W;az=(u-.5)*2*np.pi
    AZ,EL=np.meshgrid(az,el);d=np.stack([np.cos(EL)*np.sin(AZ),np.sin(EL),np.cos(EL)*np.cos(AZ)],-1)
    t=np.degrees(np.clip(el,0,None))/90;img=np.stack([np.interp(t,[s[0] for s in stops],[lin(hexc(s[1]))[k] for s in stops]) for k in range(3)],-1)[:,None,:].repeat(W,1)
    low=np.clip(-np.degrees(el)/12,0,1)[:,None,None];img=img*(1-low)+lin(hexc(ground))*low
    e=np.radians(sunel);s=np.array([0,np.sin(e),np.cos(e)]);ang=np.degrees(np.arccos(np.clip(d@s,-1,1)))
    sc=lin(hexc(suncol));up=np.clip(np.degrees(EL)/3,0,1)[...,None]
    img+=sc*(glow[0]*np.exp(-(ang/glow[1])**1.2))[...,None]*up
    if stars:
        r=np.random.default_rng(seed)
        for _ in range(stars):
            y=int(H*.48*np.arccos(1-r.random())/(np.pi/2));x=r.integers(1,W-1);b=r.random()**3*.9+.1;img[y:y+2,x:x+2]+=b*np.array([.9,.95,1.])*min(1,(H*.5-y)/(H*.1))
    if cloud:
        col,shade,cover,soft,scale,amount=cloud;h=np.clip(d[...,1],.03,None);px=d[...,0]/(h+.12)*scale+50;py=d[...,2]/(h+.12)*scale*1.6+50
        n=fbm(px,py,seed+10);n2=fbm(px+.12,py+.2,seed+10)
        a=np.clip((n-cover)/soft,0,1);a=a*a*(3-2*a)*np.clip((np.degrees(EL)-4)/14,0,1)*amount
        lit=np.clip(.5+(n-n2)*5,0,1)[...,None];c=lin(hexc(shade))*(1-lit)+lin(hexc(col))*lit;img=img*(1-a[...,None])+c*a[...,None]
    if disc:img+=sc*(np.clip((disc-ang)/.25,0,1)*2)[...,None]
    img+=(np.random.default_rng(5).random(img.shape)-.5)/255*.35*(1 if W<4000 else .0)
    o=np.clip(srgb(np.clip(img,0,1)),0,1);rng=np.random.default_rng(3);o=np.floor(o*255+rng.random((H,W,1)));Image.fromarray(np.clip(o,0,255).astype('uint8')).save(f"{out}/{name}.png",optimize=True)
sky("HarbourNight",3072,[(0,'5c4568'),(.05,'4b4068'),(.18,'27305c'),(.45,'0f1b3e'),(1,'050a1a')],'2a2848',34,'cfdcff',(.10,9),1.1,('4a4470','20264c',.5,.3,1.3,.45),1500,3)
sky("CanyonNoon",2048,[(0,'ecd5b6'),(.06,'dcd6c8'),(.2,'a2c6dd'),(.5,'5b9bce'),(1,'2f6fb0')],'c98a5a',40,'fff2d8',(.55,9),1.3,('ffffff','e6d8cc',.53,.25,1.1,.75),0,20)
sky("FrostMorning",2048,[(0,'e9dfe2'),(.06,'e4d9e0'),(.2,'b4c8e2'),(.5,'6f9dcd'),(1,'3c6aa8')],'dfe6f2',26,'ffe6cc',(.5,12),1.3,('ffffff','c9d4e6',.47,.3,1.0,.7),0,40)
sky("PalmDay",2048,[(0,'d2ecf4'),(.06,'b9e0f2'),(.2,'72bfec'),(.5,'2f92de'),(1,'1464bc')],'a8c49a',48,'fff8e6',(.5,8),1.2,('ffffff','d6e6f0',.55,.2,1.4,.9),0,60)
