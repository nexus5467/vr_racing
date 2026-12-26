import numpy as np, av,sys,os,re,html,json,concurrent.futures
from pathlib import Path
from scipy import signal
src=Path('raw158')
fs=24000
groups=['812','mustang','ev','avent','golf','sti','porsche','speciale','supra','brz','sky','truck']
def meta(key):
 meta=json.loads(Path('recordings.json').read_text('utf8'))[key]
 return meta['license'],meta['recording'],meta['credit'],meta['description']
def decode(key):
 import hashlib
 info=json.loads(Path('recordings.json').read_text('utf8'))[key]
 path=src/info['file']
 assert hashlib.sha256(path.read_bytes()).hexdigest()==info['file_sha256']
 dest=src/(key+'.npy')

 data=[]
 with av.open(str(path)) as f:
  r=av.AudioResampler(format='fltp',layout='mono',rate=fs)
  for s in f.decode(audio=0):
   for a in r.resample(s):data.append(a.to_ndarray().ravel())
  for a in r.resample(None):data.append(a.to_ndarray().ravel())
 y=np.concatenate(data);np.save(dest,y)
 return y
def scan(key):
 y=decode(key)
 f,t,s=signal.spectrogram(y,fs,nperseg=3072,noverlap=2432,nfft=6144,mode='magnitude')
 s=s[:580];f=f[:580]
 level=20*np.log10(np.sqrt(np.sum(s[9:196]**2,axis=0))+1e-7)
 peak=np.argmax(s[9:196],axis=0)+9
 rows=[]
 for l,h in ([(105,290),(290,1000)] if key=='ev' else [(38,116),(115,245),(245,590)]):
  ix=np.where((f>l)&(f<h))[0]
  band=s[ix]
  db=20*np.log10(band.max(axis=0)+1e-7)
  sizes=np.max(signal.fftconvolve(band**2,np.ones((1,10)),mode='same'),axis=0)
  stable=10*np.log10(sizes+1e-12)
  rank=stable+.5*db-.36*level
  choices=[]
  for j in np.argsort(-rank):
   if t[j]<.25 or t[j]>len(y)/fs-.28 or any(abs(t[j]-a[0])<2 for a in choices):continue
   choices.append((t[j],f[ix[np.argmax(band[:,j])]],f[peak[j]],level[j]))
   if len(choices)>=4:break
  rows.append(' '.join('%.2f:%d/%d'%(a,b,c) for a,b,c,_ in choices))
 print(key,int(len(y)/fs),meta(key)[2],*rows,sep=' | ',flush=True)
if __name__=='__main__':
 with concurrent.futures.ThreadPoolExecutor(3) as e:list(e.map(scan,groups))
