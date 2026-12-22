import numpy as np
from scipy.io import wavfile
from scipy.signal import butter,sosfilt
from pathlib import Path
F=44100
rng=np.random.default_rng(901996)
p=Path('sound')
def sin(a):return np.sin(2*np.pi*a)
def time(s):return np.arange(round(s*F))/F
def noise(t,lo,hi):
 x=sosfilt(butter(3,[lo,hi],'bandpass',fs=F,output='sos'),rng.normal(size=len(t)))
 return x/np.std(x)
def window(t,a,d):
 u=np.clip((t-a)/d,0,1)
 return np.sin(u*np.pi)**1.85
def add(x,t,d,gain,pan,fn):
 u=time(d);a=round(t*F); b=min(a+len(u),len(x))
 y=fn(u)*window(u,0,d)*gain
 x[a:b]+=y[:b-a,None]*np.array([np.sqrt(1-pan),np.sqrt(1+pan)])
def f(t,frequency):return sin(np.cumsum(frequency+0*t)/F)
def bank(n,kind):
 t=time(n+1);x=np.zeros((len(t),2))
 for c in range(2):
  y=0
  g=1+.29*sin(t*.168+c*.06)+.13*sin(t*.35+c*.35)
  if kind=='Boulevard':
   y=noise(t,74,191)*.61+noise(t,266,886)*.37+noise(t,1600,4200)*.132+sin(t*122)*.094
  if kind=='Canopy':
   y=(.33*noise(t,120,322)+.36*noise(t,378,518)+.24*noise(t,810,2480))*(.7+.33*sin(t*.093+.7))
   for j,q in enumerate([.76,3.85,7.4,12.24,15.3]):
    for k in range(3 if j%2 else 2):
     add(x,q+k*.273,.139+.071*k,1.07-k*.13,(-1)**j*.67,lambda v: sin(2.7*sin(v*4.5)+v*(1860+j*158+k*300)+22*sin(v*2.01)))
  if kind=='Narrows':
   y=(.41*noise(t,64,125)+.28*noise(t,200,384)+.12*noise(t,1060,3428))+.11*sin(t*146+.14*sin(t*.55))
   for j in range(23):
    add(x,rng.uniform(.18,n-.45),.252,.71,rng.uniform(-.89,.89),lambda u:np.exp(-u*6)*f(u,rng.uniform(612,1621)+430*np.exp(-36*u)))
  if kind=='Suspension':
   y=(noise(t,58,110)*.45+noise(t,197,401)*.31+noise(t,455,485)*.045+noise(t,815,2560)*.126)*(.62+.27*sin(t*.29))
   y+=.11*window(t,3,7)*sin(t*110+1.52*sin(t*.204))+.046*window(t,3,7)*sin(t*166)
  if kind=='Thermocline':
   y=noise(t,35,82)*.61+noise(t,141,196)*.22+noise(t,326,886)*.044+.23*sin(t*72+.59*sin(t*.121))
   for _ in range(91):
    add(x,rng.uniform(.07,n-.24),rng.uniform(.036,.164),rng.uniform(.04,.22),rng.uniform(-.8,.8),lambda u: f(u,rng.uniform(435,1355)*(1+2.45*u)))
   for j in range(3):
    add(x,1.3+6*j,2.84,.23,.36*(-1)**j,lambda u:f(u,410-21*u)*np.exp(-.75*u))
  if kind=='Plateau':
   y=.54*noise(t,62,152)+.2*noise(t,261,452)+.16*noise(t,640,1960)+.11*noise(t,377,387)
   y+=.15*window(t,3.5,7.32)*sin(t*263+.23*sin(.52*t))
  if kind=='Concourse':
   y=.48*noise(t,75,151)+.24*noise(t,251,620)+.105*noise(t,814,1655)+.091*sin(t*98+.16*sin(t*.53))
   for k,note in enumerate([330,494,554,659]):
    add(x,3+.44*k,2.72,.55,.48,lambda u:sin(u*note)*np.exp(-1.62*u)+.41*sin(u*note*2.005)*np.exp(-2.1*u))
  x[:,c]+=y*g
 if kind=='Boulevard':
  for at,side in [(1,.48),(9.66,-.73),(14.3,.62)]:
   add(x,at,2.74,.77,side,lambda u:noise(u,319,1610)*.57+.55*f(u,164+9*sin(.57*u)-25*u))
  for i in range(2):add(x,5.5+i*.45,.375,.67,-.58,lambda u: sin(375*u)+.73*sin(485*u))
 if kind=='Suspension':
  for i in range(2):add(x,6+i*2.45,2.15,.49,-.61,lambda u:sin(92*u)+.38*sin(184.05*u)+.27*sin(275.97*u))
 a=np.linspace(0,1,F)[:,None];x[:F]=x[n*F:]*np.cos(a*1.570796)+x[:F]*np.sin(a*1.570796)
 return x[:n*F]
def save(key,x,rms=.116,loop=True):
 x=np.array(x)
 if not loop:
  length=len(x);f=np.minimum(1,np.minimum(np.arange(length)/90,np.arange(length)[::-1]/740));x*=f
 x=np.tanh(x*rms/x.std())
 wavfile.write(p/(key+'.wav'),F,(x*31999).astype('i2'));print(key,len(x)/F,np.round(x.std(),3))
for n,k in enumerate(['Boulevard','Canopy','Narrows','Suspension','Thermocline','Plateau','Concourse']):save(k,bank(18+(n%3)*2,k))
for name,s in [('Relay',.22),('Rift',2.55),('CableWhip',.84),('Slab',.315),('Apex',.81),('Rival',1.67),('Drop',.46),('Boost',1.45)]:
 t=time(s)
 if name=='Relay':x=(sin(118*t)*.75+noise(t,580,2110)*.38)*np.exp(-t*68)+noise(t,145,430)*np.exp(-abs(t-.053)*112)*.91
 if name=='Rift':
  x=window(t,0,1.52)*(.43*noise(t,97,388)+.29*f(t,118+274*t)+.049*noise(t,900,3200))
  x+=window(t,.32,2.19)*(f(t,38+138*np.exp(-3*t))+.58*f(t,72+101*np.exp(-3*t))+.24*noise(t,43,134))
 if name=='CableWhip':x=window(t,0,s)*(noise(t,191,566)*.56+.36*f(t,521-340*t)+.18*noise(t,995,2940))
 if name=='Slab':
  x=(sin(62*t)+.75*noise(t,107,215)+.18*noise(t,720,1911))*np.exp(-t*31)
  x+=np.roll(x,int(F*.074))*.65
 if name=='Apex':x=window(t,0,s)*(.35*noise(t,391,1270)+.51*f(t,764+80*sin(t*6.19)+12*sin(21*t)))
 if name=='Rival':x=window(t,0,s)*(noise(t,130,551)*.66+f(t,215+45*np.tanh((.8-t)*6))+.42*f(t,430+90*np.tanh((.8-t)*6)))
 if name=='Drop':x=np.exp(-t*10)*(.56*noise(t,122,442)+.55*noise(t,710,1650)+sin(t*79))
 if name=='Boost':x=window(t,0,s)*(.43*noise(t,450,2850)+.43*noise(t,110,290)+.27*f(t,75+256*t))
 save(name,x,.152,False)
for i,(name,base) in enumerate([('Velvet12',330),('Hammer8',220),('Sprint4',110),('ArcMotor',660),('Tour6',165)]):
 t=time(2)
 p0=base*t+.024*sin(7*t)+.017*sin(18*t)
 if i==3:x=.515*sin(p0)+.245*sin(2*p0)+.09*sin(3*p0)+.37*sin(.5*p0)
 else:
  x=sin(p0)+.36*sin(2*p0+.07)+.17*sin(3*p0)+.12*sin(4*p0)+.062*sin(6*p0)
  x+=.59*sin(t*55)+.32*sin(t*82)+(.37 if i==1 else .19)*sin(t*110)
  x=x*(.84+.11*sin(t*27)+.08*sin(t*11))
 save(name,x,.134)
