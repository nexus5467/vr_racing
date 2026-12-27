from pathlib import Path
import csv,shutil,sys,json,gzip,re,hashlib
import numpy as np
from PIL import Image
dest=Path('../../VR_Art/R14_37_NEW');frames=dest/'Frames';report=dest/'Reports';qa=dest/'QA'
def keep(filename,folder,asname=None):
 src=Path(filename);shutil.copyfile(src,folder/(asname or src.name))
def selected_log(stem):
 lines=Path(stem+'.log').read_text('utf-8',errors='replace').splitlines()
 assert not any(x.startswith('FAIL ') or 'Exception:' in x or 'Shader error' in x for x in lines),stem
 assert any('ROUND BENCH done=True' in x for x in lines),stem
 return ('\n'.join(x.rstrip() for x in lines if x.startswith(('R177 ','R176 ','R175 ','R174 ','R173 ','R172 ','R170 DATA ','R160 BENCH ','R147 showroom ','ROUND BENCH done=')))+'\n')
def picture(src,name):
 with Image.open(src) as im:
  assert im.width>=1280 and im.height>=720
  im.verify()
 keep(src,frames,name)
if 'shots' in sys.argv:
 for label in ['Old','New']:
  stem='Gallery177'+label
  logs=selected_log(stem)
  if label=='New':
   assert 'shared hinge shell and key backing OK' in logs and 'pinned=True' in logs and 'mounted=202316' in logs and 'R175 Crystal covers=True' in logs
  (report/(stem+'.txt')).write_bytes(logs.encode())
  for key in ('Front','Side','Lens','Grille','Arch','Hood','Seam','Door','Entry','Off','Wheel','Handle','Glass','Hall','Roof','Coach','Sky','Gms','Tail','Haunch','Shut','Open','Trim','Pilot','TailLens','Pipes','Apron','Corner','Cluster','Gleam','Cab9','Cab10','Cab11'):picture(stem+key+'.png',label+key+'.png')
  stem='StreetCam177'+label+'ArcPhoto'
  (report/(stem+'.txt')).write_bytes(selected_log(stem).encode())
  for key in ['Arch','Lamp']:picture(stem+'_'+key+'150.jpg',label+'Road'+key+'.jpg')
  for j in [76,225,314]:picture(stem+'_Boulevard'+str(j)+'.jpg',label+'Avenue'+str(j)+'.jpg')
  stem='Screen177'+label+'QHDNightNative'
  (qa/(stem+'.txt')).write_bytes(selected_log(stem).encode())
  keep(stem+'_clock.csv',qa);keep(stem+'_View425.png',qa);picture(stem+'_View840.png',label+'Grid.png')
 for f in ['GPU177.csv','GPU177.md']:keep(f,report)
 a,b=[np.array(Image.open(frames/f'New{key}.png')).astype(float)[:,:,:3] for key in ('Front','Off')]
 delta=abs(a-b).max(2);assert (delta>8).sum()>5000
 h={'different_over_8':int((delta>8).sum()),'peak_rgb_change':int(delta.max()),'resolution':[int(a.shape[1]),int(a.shape[0])]}
 for key in ('Raw','Filtered'):
  data=Path('Gallery177New'+key+'.rgba').read_bytes()
  (qa/(key+'.rgba.gz')).write_bytes(gzip.compress(data,mtime=0))
  x=np.frombuffer(data,dtype='u1').reshape(320,400,4).astype(float)
  Image.fromarray(np.uint8(np.clip(x[...,:3]*np.array([1.45,2.3,2.6]),0,255))).save(frames/(key+'.png'))
  h[key]=dict(coverage=float(x[:,:,3].mean()/255),active=int(np.sum(x[:,:,3]>0)),paint_row_delta=float(abs(np.diff(x[:,:,0],axis=1)).mean()),alpha_row_delta=float(abs(np.diff(x[:,:,3],axis=1)).mean()))
 assert h['Filtered']['paint_row_delta']<h['Raw']['paint_row_delta']
 (report/'Stone177.json').write_text(json.dumps(h,indent=2))
 print(h)
if 'tiers' in sys.argv:
 rows=list(csv.DictReader(Path('Gallery177New_tiers.csv').read_text('utf-8-sig').splitlines()))
 assert len(rows)==12
 annotations=[]
 for i,row in enumerate(rows):
  assert int(row['id'])==i
  text=selected_log(f'SeatWheel177_{i}')
  line=next(x for x in text.splitlines() if x.startswith('R174 TIER drive'))
  fields=dict(pair.split('=') for pair in line.split()[3:] if '=' in pair)
  assert int(fields['slot'])==i and fields['cabin']=='True' and fields['draw']=='0' and int(fields['near'])<=int(fields['limit'])
  assert int(row['near'])>int(row['mid'])>int(row['far'])>0
  row['driver']=fields['wheels']
  assert int(row['driver'])>0
  if i>=9:assert f'R176 Coach slot={i} gallery=False' in text,text[:600]
  annotations.append(line)
 (report/'Driver177.txt').write_bytes(('\n'.join(annotations)+'\n').encode())
 with (report/'Tiers177.csv').open('w',encoding='utf8',newline='') as stream:
  out=csv.DictWriter(stream,fieldnames=list(rows[0]),lineterminator='\n')
  out.writeheader();out.writerows(rows)
 print('12 models wheel counts',*[sum(int(row[k]) for row in rows) for k in ['near','mid','far','driver']])
if 'perf' in sys.argv:
 for n in ['Bridge177.md','Bridge177.csv','Marks177.csv','Changes177.csv','Events177.csv','Submit177.csv','Slow177.csv','Mirrors177.csv','Streaming177.csv']:keep(n,report)
 shutil.copytree('Raw177',qa/'Raw177',dirs_exist_ok=True)

print('media verified')
