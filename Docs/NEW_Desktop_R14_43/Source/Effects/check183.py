"""Run with a path to R14.42 VRwork/R14. Re-evaluates the envelopes on existing contact telemetry.
No Unity process, game files, audio output or device needed. Does not predict new vehicle physics."""
from pathlib import Path
import csv,json,sys,math,itertools
root=Path(sys.argv[1])
def unit(x):return max(0,min(1,x))
def every(hz,sec):
 f=t=0
 for j in range(round(hz*sec)):
  f+=(1-f)*(1-math.exp(-9/hz))
  t+=(.30+.70*f-t)*(1-math.exp(-12/hz))
 return round(t,5)
def replay(tag):
 data=list(csv.DictReader((root/(tag+'_heat.csv')).open(encoding='utf8')))
 groups=itertools.groupby(data,key=lambda x:x['tick'])
 old=[];fresh=[];grit=[];weights=[]
 cue=tone=release=scrub=0
 dt=.05;rack=1
 for tick,patch in groups:
  band=rolling=front=0;down=0
  for x in patch:
   v=float(x['kmh'])/3.6
   if x['ground']=='0' or v<2:continue
   down+=1
   texture=unit((float(x['slip'])*unit((v-2)/5)-.026)/.914)
   lat=abs(float(x['side']));load=unit(float(x['load'])*.78)
   if int(x['id'])<2:front+=texture*lat*load
   work=unit((float(x['treadW'])-1450)/18550)
   band=max(band,texture*(.23+.77*lat)*(.63+.18*load+.19*work))
   rolling=max(rolling,texture*(.59+.41*abs(float(x['long'])))*(.72+.28*load))
  g=1-.14*unit(front*.66)
  rack=rack+(g-rack)*(1-math.exp(-14*dt)) if down else 1
  weights.append(rack)
  last=tone
  cue=cue+(band-cue)*(1-math.exp(-(9 if band>cue else 15)*dt)) if down else 0
  target=band*(.30+.70*cue)
  tone=last+(target-last)*(1-math.exp(-(12 if target>last else 10)*dt)) if down else 0
  release=max(release*math.exp(-14*dt),max(0,last-band)*.45) if down else 0
  tread=max(rolling,release)
  scrub=scrub+(tread-scrub)*(1-math.exp(-(31 if tread>scrub else 15)*dt)) if down else 0
  old.append(float(x['squeal']));fresh.append(tone);grit.append(scrub)
 assert min(weights)>=.86-1e-5
 assert all(0<=x<=1.001 for x in fresh+grit)
 return dict(samples=len(fresh),oldPeak=max(old),newCurvePeak=round(max(fresh),5),
     oldFramesAbove90=sum(x>.90 for x in old),newCurveFramesAbove90=sum(x>.90 for x in fresh),minRackWeight=round(min(weights),5))
tested=0
for ix,j,loss in itertools.product(range(-30,31),range(-30,31),range(15)):
 k=ix*.1;part=j*.08;kg=k
 if part*k>0:kg=k-math.copysign(loss*.01*min(abs(k),abs(part)),k)
 assert abs(kg)<=abs(k) and kg*k>=0 and abs(kg)+1e-7>=abs(k)*.86
 tested+=1
r={'constantDemand':{hz:{str(d):every(hz,d) for d in [.1,.2,.3,.5]} for hz in [20,60,90,120,144]},
   'torqueCombinations':tested,
   'priorTelemetry':{n:replay(n) for n in ['Perf182ReelSkidKeys812','Perf182SkidKeysCoast812','Perf182SkidKeysNight812','Perf182SkidKeysPG86','Perf182SkidKeysS34','Perf182SkidKeysGMS']}}
print(json.dumps(r,indent=2))
