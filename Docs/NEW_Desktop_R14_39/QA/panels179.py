from pathlib import Path
import re,sys,shutil,csv
from PIL import Image
import numpy as np
base=Path('../../VR_Art/R14_39_NEW')
q=base/'QA'
frames=base/'Frames'
rep=base/'Reports'
if 'panels' in sys.argv:
 rows=[];details=[]
 for i,id in enumerate((0,1,3,4,6,7,9,10,12,13,15,17)):
  tag='SeatWheel179_'+str(i)
  samples={}
  for k in ('Old','New'):
   name=tag if k=='New' else tag.replace('_','Old_')
   text=Path(name+'.log').read_text('utf8',errors='replace')
   assert 'ROUND BENCH done=True' in text and 'Exception:' not in text
   eye=[line for line in text.splitlines() if line.startswith('R179 eye ')]
   assert len(eye)==4 and all('camera=True' in t for t in eye),name
   if 1<=i<=8:assert all('generated=True' in t for t in eye),name
   if k=='New':assert f'R179 instruments cabin={id} ' in text,(name,id)
   details+=['['+name+']']+[line for line in text.splitlines() if line.startswith(('R179 instruments','R179 dial sample','R178 cabin id','R179 eye '))]
   for tick in (58,115,206):
    path=Path(f'{name}_Panel{tick}.jpg')
    line=next(s for s in text.splitlines() if s.startswith('R179 dial sample ') and f'tick={tick} ' in s)
    im=np.array(Image.open(path).convert('RGB'),dtype='i2')
    assert im.shape==(810,1440,3) and im.std()>6
    if k=='New':
     dif=np.abs(im-samples[tick])
     rows.append([i,id,tick,int((dif.max(2)>8).sum()),round(float(dif.mean()),4),*re.findall(r'(?:kmh|brake|throttle)=([\d.]+)',line)])
    else:samples[tick]=im
    shutil.copyfile(path,frames/f'{k}D{i}_{tick}.jpg')
 assert len(rows)==36
 with (rep/'Dials179.csv').open('w',encoding='utf8',newline='') as f:
  writer=csv.writer(f,lineterminator='\n');writer.writerow(['slot','cabin','tick','pixels_over_8','mean_rgb_abs','kmh','brake','throttle']);writer.writerows(rows)
 (rep/'Dials179.txt').write_bytes(('\n'.join(details)+'\n').encode())
 print('36 pairs, counts',[(i,min(row[3] for row in rows if row[0]==i)) for i in range(12)])
if 'encounter' in sys.argv:
 n='Tour179NightPark'
 t=Path(n+'.log').read_text('utf8',errors='replace')
 assert 'ROUND BENCH done=True' in t
 lines=[x for x in t.splitlines() if x.startswith(('R179 encounter','R179 audio','R145 call','R179 water inactive'))]
 (rep/'Encounter179.txt').write_bytes(('\n'.join(lines)+'\n').encode())
 print('\n'.join(lines))
 for j in range(7):
  for k in ('Follow','Survey'):
   path=Path(f'{n}_{k}{j}.jpg')
   if path.exists():
    with Image.open(path) as im:assert im.size==(1440,810)
    shutil.copyfile(path,frames/(k+str(j)+'.jpg'))
