"""Headland — original, 48 bars @ 120 BPM. The three loops share a transport."""
import numpy as np
from scipy.signal import butter,sosfilt,fftconvolve
from scipy.io import wavfile
from pathlib import Path
import math
F=44100
D=96
T=D*F
base=Path('sound');base.mkdir(exist_ok=True)
rng=np.random.default_rng(904124)
def sin(x):return np.sin(2*np.pi*x)
def hz(n):return 440*2**((n-69)/12)
def filt(a,f,k='lowpass',order=2):return sosfilt(butter(order,f,k,fs=F,output='sos'),a,axis=0)
def time(d):return np.arange(int(F*d))/F
def noise(t,l,h):
 a=filt(rng.normal(size=len(t)),[l,h],'bandpass',3);return a/a.std()
def mix(bus,t,x,pan=0,amp=1):
 a=round(t*F)%T
 lr=np.stack((x*np.sqrt(1-pan),x*np.sqrt(1+pan)),1)*.7071*amp
 n=min(len(x),T-a);bus[a:a+n]+=lr[:n]
 if n<len(x):bus[:len(x)-n]+=lr[n:]
def room(x,strength,d=3.45,h=4100):
 t=time(d)
 for c in range(2):
  ir=noise(t,230,h)*np.exp(-t*5.2/d)*np.clip((t-.025)*56,0,1)
  ir/=np.linalg.norm(ir)
  a=fftconvolve(x[:,c],ir);x[:,c]+=strength*a[:T];x[:len(a)-T,c]+=strength*a[T:]
 return x
def duck(x,k):
 t=time(2)
 v=1-k*np.exp(-(t%.5)*14)
 v[:]=np.minimum(v,1-k*np.clip((t%.5-.481)*54,0,1)**2)
 return x*np.tile(v,48)[:,None]
def save(name,x,rms,cut=33):
 x=filt(np.vstack([x[-F:],x]),cut,'highpass')[F:]
 x=x*(rms/np.sqrt((x*x).mean()))
 x=.91*np.tanh(x/.91)
 print(name,round(20*np.log10(np.max(abs(x))),2),round(20*np.log10(np.sqrt((x*x).mean())),2),flush=True)
 wavfile.write(base/(name+'.wav'),F,(x*32766).astype('i2'))
 return x.astype('f4')
def tone(note,d,mode):
 t=time(d);f=hz(note)
 if mode=='sky':
  s=0
  for k in [-.0038,0,.0031]:
   p=t*f*(1+k)+rng.random()+.08*sin(t*.31+rng.random())
   s+=(sin(p)+sin(2*p)*.38+sin(3*p)*.19+sin(4*p)*.067+sin(6*p)*.024)
  return s*.38*np.minimum(1,t/.54)**1.31*np.minimum(1,(d-t)/1.8)**1.65
 if mode=='bell':
  p=f*t+.014*sin(4.6*t)
  a=sin(p+.21*sin(2*p)*np.exp(-3*t))+.27*sin(2.007*p)*np.exp(-2.2*t)+.045*sin(4.024*p)*np.exp(-4*t)
  return a*np.minimum(1,t*97)*np.exp(-3.3*t/d)*np.minimum(1,(d-t)*7)
 if mode=='lead':
  p=f*t+.114*sin(4.38*t)*np.clip(t-.11,0,.7)
  a=sin(p)+.47*sin(p*.996)+.36*sin(2*p)+.23*sin(3*p)*np.exp(-t*4)+.14*sin(5*p)*np.exp(-7*t)
  return a*np.minimum(1,t/.041)*np.exp(-1.91*t/d)*np.minimum(1,(d-t)*4.5)
 if mode=='bass':
  p=f*t+.08*(1-np.exp(-42*t))
  a=sin(p)+.46*sin(2*p+.05)+np.exp(-11*t)*(.48*sin(3*p)+.22*sin(5*p)+.087*sin(8*p))
  return np.tanh(a*1.47)*np.minimum(1,t*183)*np.exp(-.54*t/d)*np.minimum(1,(d-t)*18)
 p=f*t; a=sin(p+.065*sin(3*p))+.31*sin(2*p)*np.exp(-8*t)+.26*sin(3*p)*np.exp(-11*t)
 return a*np.minimum(1,t*333)*np.exp(-5*t/d)*np.minimum(1,(d-t)*30)
chords=[
 (30,[49,52,57,61,68]),(26,[50,54,57,61,64]),(33,[49,52,57,59,64]),(28,[47,52,56,59,66]),
 (30,[49,54,57,64,68]),(26,[45,50,54,57,61]),(33,[45,52,56,61,64]),(28,[47,52,57,59,66]),
 (26,[50,54,57,61,64]),(28,[47,52,56,59,64]),(30,[49,52,57,61,66]),(25,[49,56,61,64,68]),
 (26,[45,50,54,57,64]),(35,[47,50,54,57,61]),(28,[47,52,56,59,66]),(28,[47,52,57,59,64]),
 (30,[49,54,57,61,68]),(33,[45,52,57,59,61]),(26,[50,54,57,61,64]),(28,[47,52,56,59,66]),
 (26,[45,50,54,57,61]),(28,[47,52,56,59,64]),(25,[49,52,56,61,64]),(28,[47,52,57,59,66])]
sky=np.zeros((T,2),'f4');pulse=np.zeros_like(sky);light=np.zeros_like(sky)
for b,(bass,ch) in enumerate(chords):
 at=b*4
 for j,n in enumerate(ch):
  mix(sky,at-.13+j*.044,tone(n,5.8,'sky'),[-.46,.34,.08,-.26,.51][j],[.54,.46,.39,.26,.16][j])
 for j,idx in enumerate([0,2,4,3,1,3,4,2]):
  if (b+j)%5==2:continue
  mix(sky,at+j*.5+.012*(j%2),tone(ch[idx]+(12 if idx<2 else 0),2.31,'bell'),np.sin(j+b)*.57,.093 if j else .163)
 for j,idx in enumerate([0,2,3,1,4,2,3,2,0,3,4,2,1,2,4,3]):
  if b<2 or (b%8==7 and j>11):continue
  mix(pulse,at+j*.25+.009*(j%2),tone(ch[idx],.407,'plk'),.4*sin(j*.12),(.19 if j%3 else .26)*(.72 if b<8 else 1))
 for k,d,n in [(0,.435,0),(.75,.17,12),(1,.41,0),(1.5,.38,7),(2,.61,0),(2.75,.20,12),(3,.39,0),(3.48,.44,7 if b%2 else 12)]:
  if b%8==7 and k>3:continue
  mix(pulse,at+k,tone(bass+n,d,'bass'),0,.76 if n==0 else .39)
motif=[
 [(0,1.24,73),(1.48,.48,69),(2,1.2,76),(3.26,.55,73)],
 [(0,.8,69),(.98,.76,66),(2,1.83,64)],
 [(.47,.48,64),(1,.72,69),(1.97,1.06,71),(3,.93,73)],
 [(0,1.14,71),(1.51,.45,68),(2.01,1.34,66)],
 [(0,1.33,69),(1.5,.59,73),(2,1.05,76),(3,.92,78)],
 [(.25,.59,76),(1,1.6,73),(2.95,1,69)],
 [(0,1.3,64),(1.52,.54,68),(2,1.86,71)],
 [(0,.82,73),(.97,.91,71),(2,1.9,69)]]
for b in range(24):
 if b in (0,1,8,9,14,15,23):continue
 for j,(at,d,n) in enumerate(motif[b%8]):
  if b==11 and j>1:continue
  actual=n-(12 if 8<=b<16 else 0)
  gain=.62 if b<8 else .52 if b<16 else .75
  mix(light,b*4+at,tone(actual,d+.18,'lead'),.08,gain)
  mix(light,b*4+at+.034,tone(actual-12,d+.32,'bell'),-.27,gain*.67)
for bar in range(48):
 start=bar*2;mode=bar%16
 for j in range(4):
  if mode==15 and j>0:continue
  t=time(.48);ph=49*t+2.4*(1-np.exp(-39*t))+.58*(1-np.exp(-93*t))
  kick=(sin(ph)+.18*sin(ph*2)*np.exp(-24*t))*np.minimum(1,t*1220)*np.exp(-11.6*t)*np.minimum(1,(.48-t)*98)
  kick+=.088*noise(t,700,5200)*np.exp(-119*t)
  mix(pulse,start+.5*j,kick,0,1.62 if j==0 else 1.29)
  if j%2:
   t=time(.285)
   sn=.54*sin(178*t+.5*(1-np.exp(-26*t)))*np.exp(-22*t)+.39*noise(t,995,7800)*np.exp(-18*t)+.152*noise(t,440,1980)*np.exp(-10*t)
   mix(pulse,start+j*.5+.005,sn*np.minimum(1,t*2240)*np.minimum(1,(.285-t)*67),-.08,.83)
   for k in [0,.017,.028]:mix(pulse,start+j*.5+k,noise(t,1300,5700)*np.exp(-35*t),.45,.127)
  if bar>=3:
   t=time(.167)
   for k in [0,.125,.25,.375]:
    if (k==.125 or k==.375) and (mode<6 or (j%2==0)):continue
    mix(pulse,start+j*.5+k+.008*(k==.375),noise(t,6500,14500)*np.exp(-t*(29 if k==.25 else 72)),.33 if k==.25 else -.31,.13 if k==.25 else .053)
 if mode in (7,15):
  t=time(1.85); x=noise(t,3600,11200)*.45+noise(t,890,3100)
  mix(pulse,start+.28,x*np.minimum(1,t/1.65)**3*np.minimum(1,(1.85-t)*12),.12,.097)
light+=np.roll(light[:,::-1],int(.375*F),axis=0)*.26+np.roll(light,int(.75*F),axis=0)*.128
sky=save('GlassArcs',duck(room(sky,.18),.09),.112,70)
pulse=save('Switchbacks',duck(pulse,.086),.132,28)
light=save('Lighthouse',room(light,.27,4.35),.117,120)
wavfile.write('HeadlandMaster.wav',F,(np.tanh((sky*.68+pulse*.71+light*.52)*1.14)*31800).astype('i2'))
