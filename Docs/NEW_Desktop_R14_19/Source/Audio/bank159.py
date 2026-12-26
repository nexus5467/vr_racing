"""NEW R14.19. Python 3, NumPy/SciPy and PyAV. Place originals in raw158 as in recordings.json."""
from pathlib import Path
import hashlib, json, sys, struct, csv
import numpy as np, av
from scipy import signal
root=Path(__file__).resolve().parent
out=root/'bank159';out.mkdir(exist_ok=True)
fs=24000
sources=json.loads((root/'recordings.json').read_text('utf8'))
keys=['812','mustang','ev','avent','golf','sti','porsche','speciale','supra','brz','sky','truck']
points=[(47.26,157.45,103.48),(59.90,166.84,74.52),(4.97,5.29,5.77),(55.13,258.22,388.86),
 (383.29,267,271.61),(48.49,250.46,147.21),(13.80,35.24,31.58),(1.61,11.32,30.17),
 (.60,20.25,1.56),(330.78,33.53,344.28),(409.90,230.81,233.08),(24.97,52.30,12.06)]
def read(k):
 info=sources[k];p=root/'raw158'/info['file']
 assert hashlib.sha256(p.read_bytes()).hexdigest()==info['file_sha256']
 buf=[]
 with av.open(str(p)) as f:
  r=av.AudioResampler(format='fltp',layout='mono',rate=fs)
  for s in f.decode(audio=0):
   for a in r.resample(s):buf.append(a.to_ndarray().ravel())
  for a in r.resample(None):buf.append(a.to_ndarray().ravel())
 return np.concatenate(buf)
def extract(x,center,band,sec,i):
 # Find a locally stationary loop. Use a matched overlap, and favour
 # similar energy in all eight blocks so that the joint will not pulse.
 lo=round(sec*fs);search=3360;fade=1728
 span=lo+search+fade
 filt=signal.butter(4,band,fs=fs,btype='bandpass',output='sos')
 start=max(0,min(len(x)-span-30720,round(fs*center)-span//2-15360))
 v=signal.sosfiltfilt(filt,x[start:start+span+30720].astype(np.float64))
 candidates=[]
 for j in range(1104+i*33,29760,840):
  a=v[j:j+fade];b=v[j+lo:j+span]
  cor=signal.correlate(b,a,mode='valid')/np.sqrt(np.maximum(1e-16,(a@a)*signal.fftconvolve(b*b,np.ones(fade),mode='valid')))
  m=lo+int(np.argmax(cor));win=v[j:j+m]
  loud=np.sqrt(np.mean(win**2))
  rel=np.std(np.sqrt(np.mean(win[:m//8*8].reshape(8,-1)**2,axis=1)))/(loud+1e-10)
  metric=cor.max()-.68*rel+.056*np.log(1e-8+loud)-.22*abs(j-15360)/15360
  candidates.append((metric,j,m,cor.max()))
 _,j,m,match=max(candidates)
 a=v[j:j+m].copy()
 blend=np.sin(np.linspace(0,np.pi/2,fade))**2
 a[:fade]=a[:fade]*blend+v[j+m:j+m+fade]*(1-blend)
 # Circular de-essing/compression avoids a hidden gain reset at wrap.
 a-=a.mean()
 assert np.std(a)>1e-6
 a=np.tanh(a*(.32/np.std(a)));a-=a.mean()
 a=np.clip(a*(.205/np.std(a)),-.98,.98)
 return np.rint(a*32767).astype('<i2'),(start+j)/fs,(start+j+m+fade)/fs,match
def run():
 rows=[];checks=[]
 for n,k in enumerate(keys):
  x=read(k)
  l,m,h=points[n]
  bands=[('low',l,(38,1250),.40),('mid',m,(65,1650),.38),('high',h,(115,1770),.34),
         ('idle',l+.15,(31,320),.59),('intake',h-.09,(390,2020),.37),
         ('exhaust',m-.16,(48,490),.49),('overrun',h+.24,(66,740),.44)]
  if k=='ev':
   bands=[('low',4.97,(82,760),.4),('mid',5.29,(125,1110),.39),('high',5.77,(173,1400),.37),
          ('rolling',5.11,(88,260),.48),('whine',5.04,(355,1430),.34),
          ('drive',5.44,(132,470),.44),('regen',5.82,(155,700),.41)]
  pack=bytearray(b'R19P')
  for i,(name,seed,band,dur) in enumerate(bands):
   f,start,stop,score=extract(x,seed,band,dur,i)
   pack+=struct.pack('<I',len(f))+f.tobytes()
   rows.append((n,k,i,name,round(start,6),round(stop,6),*band,len(f),round(score,4)))
  fn=f'R158Voice{n:02d}.bytes'
  (out/fn).write_bytes(pack)
  checks.append(hashlib.sha256(pack).hexdigest()+'  '+fn)
  print(k,len(pack),flush=True)
 with (out/'Layers.csv').open('w',encoding='utf8',newline='') as f:
  w=csv.writer(f,lineterminator='\n');w.writerow('slot,source,index,role,start_sec,end_sec,low_hz,high_hz,frames,join_correlation'.split(','));w.writerows(rows)
 (out/'Samples.txt').write_text('\n'.join(checks)+'\n',encoding='utf8')
if __name__=='__main__':run()
