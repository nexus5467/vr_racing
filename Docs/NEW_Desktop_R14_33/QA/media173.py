from pathlib import Path
import csv,shutil,sys,json,gzip,re,hashlib
import numpy as np
from PIL import Image
dest=Path('../../VR_Art/R14_33_NEW');frames=dest/'Frames';report=dest/'Reports';qa=dest/'QA'
def keep(filename,folder):
 src=Path(filename)
 shutil.copyfile(src,folder/src.name)
def selected_log(stem):
 lines=Path(stem+'.log').read_text('utf-8',errors='replace').splitlines()
 assert not any(x.startswith('FAIL ') or 'Exception:' in x or 'Shader error' in x for x in lines)
 assert any('ROUND BENCH done=True' in x for x in lines),stem
 return ('\n'.join(x.rstrip() for x in lines if x.startswith(('R173 ','R172 ','R170 DATA ','R160 BENCH ','R147 showroom ','ROUND BENCH done=')))+'\n')
if 'performance' in sys.argv:
 for n in ['GPU173.csv','GPU173.md','Bridge173.md','Bridge173.csv','Changes173.csv','Events173.csv','Slow173.csv']:keep(n,report)
 shutil.copytree('Raw173',qa/'Raw173',dirs_exist_ok=True)
 table=list(csv.DictReader(Path('GPU173.csv').read_text().splitlines()))
 assert len(table)==8
 for row in table:
  name=row['name'];keep(name+'_clock.csv',qa)
  (qa/(name+'.txt')).write_bytes(selected_log(name).encode())
  for tick in (425,840):keep(name+'_View'+str(tick)+'.png',frames)
if 'cars' in sys.argv:
 for year in ['Old','New']:
  for typ,keys in [('Arc',['Arch150','Hood150','Lamp150','Coat150','Arch213','Hood213']),('Night',['Low151','Low222','Low375','Nose151'])]:
   stem='StreetCam173'+year+typ+'Photo'
   (report/(stem+'.txt')).write_bytes(selected_log(stem).encode())
   for key in keys:
    f=Path(stem+'_'+key+'.jpg')
    with Image.open(f) as im:im.verify()
    shutil.copyfile(f,frames/(year+key+'.jpg'))
 log=selected_log('StreetCam173NewNightPhoto')
 assert 'mask=FFFFFFFF' in log and 'segments=0 ' not in log
 assert 'width=0 segments=0 mask=0 frames=0 bodies=0' in selected_log('StreetCam173NewArcPhoto')
 keep('StreetCam173NewNightPhoto_Wake151.png',frames)
if 'hall' in sys.argv:
 log=selected_log('Gallery173')
 assert '251848' in log and 'gone=True' in log
 (report/'Gallery173.txt').write_bytes(log.encode())
 for name in ['HallOn.png','HallOff.png','HallSide.png']:keep(name,frames)
 a,b=[np.array(Image.open(f'Hall{key}.png')).astype(float)[:,:,:3] for key in ('On','Off')]
 delta=abs(a-b).max(2)
 assert (delta>8).sum()>5000
 h={'different_over_8':int((delta>8).sum()),'peak_rgb_change':int(delta.max()),'resolution':[int(a.shape[1]),int(a.shape[0])]}
 for key in ('Raw','Filtered'):
  data=Path(key+'.rgba').read_bytes()
  (qa/(key+'.rgba.gz')).write_bytes(gzip.compress(data,mtime=0))
  # False-colour diagnostic code values, no photographic input.
  x=np.frombuffer(data,dtype='u1').reshape(256,320,4).astype(float)
  channels=x[...,:3]
  Image.fromarray(np.uint8(np.clip(channels*np.array([1.45,2.3,2.6]),0,255))).save(frames/(key+'.png'))
  h[key]=dict(coverage=float(x[:,:,3].mean()/255),active=int(np.sum(x[:,:,3]>0)),
    paint_row_delta=float(abs(np.diff(x[:,:,0],axis=1)).mean()),alpha_row_delta=float(abs(np.diff(x[:,:,3],axis=1)).mean()))
 assert h['Filtered']['paint_row_delta']<h['Raw']['paint_row_delta']
 (report/'Stone173.json').write_text(json.dumps(h,indent=2))
 print(h)
print('media verified')
