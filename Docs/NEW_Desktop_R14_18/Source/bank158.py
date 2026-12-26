"""Extract three loopable engine textures per car, from attributed vehicle sound files.
Run from this folder. Store the downloaded .opus / .ogg as raw158/<key>.<suffix>.
Uses field158.py, NumPy/SciPy/PyAV. Seeds are in seconds; original file attribution is in RECORDINGS.md.
"""
from field158 import *
import hashlib,struct,csv
seeds=[
 (47.26,157.45,103.48),(59.90,166.84,74.52),(4.97,5.29,5.77),(55.13,258.22,388.86),
 (383.29,267,271.61),(48.49,250.46,147.21),(13.80,35.24,31.58),(1.61,11.32,30.17),
 (.60,20.25,1.56),(330.78,33.53,344.28),(409.90,230.81,233.08),(24.97,52.30,12.06)]
labels=['812 GTS','V8 Fastback','Electric GT','Hypercar','Pocket Rocket','Rally Hatch','Targa','Track Day','Widebody','PG86','S34','GMS 4x4']
def render(y,t,ev):
 # Match the local exhaust periods at both loop ends, then crossfade their phases.
 n=round(t*fs);z=y[n-5600:n+5600].astype(float)
 band=[90,1140] if ev else [34,2050]
 v=signal.sosfiltfilt(signal.butter(3,band,fs=fs,btype='bandpass',output='sos'),z)
 k=1620;lo=5360;hi=8160
 a=v[900:900+k];b=v[900+lo:900+hi+k]
 corr=signal.correlate(b,a,mode='valid')/np.sqrt(np.maximum(1e-12,np.dot(a,a)*signal.convolve(b*b,np.ones(k),mode='valid')))
 m=int(corr.argmax())+lo
 f=v[900:900+m].copy()
 w=.5-.5*np.cos(np.linspace(0,np.pi,k))
 f[:k]=f[:k]*w+v[900+m:900+m+k]*(1-w)
 f-=np.mean(f)
 f=np.tanh(f*(.35/np.std(f)));f-=np.mean(f);f*=.21/np.std(f)
 f=np.clip(f,-.99,.99)
 return np.rint(f*32767).astype('<i2'),corr.max(),(n-4700)/fs,(n-4700+m+k)/fs
def run():
 out=Path('bank158');out.mkdir(exist_ok=True)
 md=['# NEW R14.18 · 实车声音来源与署名','',
 '每辆车使用独立的三段实车声音纹理。保留实时合成层提供连续的转速、扭矩和换挡反馈。下表标明音色参考车型，实车并未逐台对应游戏车辆。812 GTS 使用 812 Superfast，同车系也会有排气和收音差异。','',
 'The following original vehicle field recordings were obtained from Wikimedia Commons. Each source links to its file description, uploader credits, original publication and license. For each game vehicle we selected three short sections, downmixed to mono, resampled to 24 kHz, filtered, levelled and phase-matched the loop joints. The resulting PCM samples are used at variable speed and mixed with real-time synthesis. No affiliation or endorsement is implied.','',
 'The individual modified recording assets retain the linked Creative Commons 3.0 terms. The independently stored Electric GT and GMS 4×4 sample files and their new audio demos are distributed under CC BY-SA 3.0. Other new recording samples are CC BY 3.0. The underlying field recordings remain credited to the authors below. Historical demonstrations and project code keep their existing terms.','',
 '素材信息按抓取时文件说明页的署名和许可记录。部分转载录音在 Commons 尚未完成人工许可复核。公开商业发行前建议向原作者再确认。','',
 '| 文件 | 游戏车辆 | 原作者 | 原始录音与说明 | 许可 | 采样区间（秒） |','|---|---|---|---|---|---|']
 hashes=[]
 for i,k in enumerate(groups):
  y=decode(k);b=bytearray(b'R18P')
  seg=[];scores=[]
  for t in seeds[i]:
   f,score,u,v=render(y,t,k=='ev')
   b+=struct.pack('<I',len(f))+f.tobytes()
   seg.append(f'{u:.3f}–{v:.3f}');scores.append(round(float(score),2))
  name=f'R158Voice{i:02d}.bytes'
  (out/name).write_bytes(b)
  lic,title,author,url=meta(k)
  assert lic.rstrip('/').endswith(('by/3.0','by-sa/3.0'))
  label='CC BY-SA 3.0' if 'by-sa' in lic else 'CC BY 3.0'
  link=url.replace('(','%28').replace(')','%29')
  md.append(f'| {name} | {labels[i]} | {author} | [{title}]({link}) | [{label}]({lic}/) | '+', '.join(seg)+' |')
  hashes.append(hashlib.sha256(b).hexdigest()+'  '+name)
  print(i,k,len(b),scores)
 (out/'RECORDINGS.md').write_text('\n'.join(md)+'\n',encoding='utf8')
 (out/'Samples.txt').write_text('\n'.join(hashes)+'\n',encoding='utf8')
if __name__=='__main__':run()
