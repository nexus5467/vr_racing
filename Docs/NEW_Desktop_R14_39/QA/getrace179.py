from pathlib import Path
import shutil, sys, math,re,csv
from PIL import Image
d=Path('../../VR_Art/R14_39_NEW')
q=d/'QA';rep=d/'Reports';frames=d/'Frames'
if 'extra' in sys.argv:
 for i in (0,9,10,11):
  n=f'Facets179Photo{i}'
  lines=Path(n+'.log').read_text('utf8',errors='ignore').splitlines()
  assert any('ROUND BENCH done=True' in v for v in lines)
  (rep/(n+'.txt')).write_bytes(('\n'.join(x for x in lines if x.startswith(('R179 ','R178 ','R177 ','R174 TIER ','ROUND BENCH done'))) + '\n').encode())
  for k in ('RunFront','RunFlank','StandNose'):
   p=Path(n+'_'+k+'.jpg')
   assert p.exists()
   shutil.copyfile(p,q/p.name)
 print('12 exterior photos')
if 'light' in sys.argv:
 records=[]
 for tag in ('Night','Light','OldNight','OldLight'):
  n=f'Tour179{tag}Park'
  lines=Path(n+'.log').read_text('utf8',errors='ignore').splitlines()
  checks=[x for x in lines if x.startswith('R179 route shot=')]
  print(n,len(checks))
  assert len(checks)==10 and any('ROUND BENCH done=True' in v for v in lines)
  for i in range(10):
   x=next(s for s in checks if f'shot={i} ' in s)
   vals=[float(z) for z in re.findall(r'[-+]?\d+\.\d+',x[x.index(' sky='):])]
   assert len(vals)==16 and all(math.isfinite(g) for g in vals) and vals[-1]==1 and sum(vals[:3])>.01,(x,vals)
   records.append(tag+' '+x)
   p=Path(n+f'_Seat{i}.jpg')
   with Image.open(p) as im:
    assert im.size==(1440,810) and im.convert('L').getextrema()[1]>68
   shutil.copyfile(p,frames/(tag+str(i)+'.jpg'))
 (rep/'Light179.txt').write_bytes(('\n'.join(records)+'\n').encode())
if 'stats' in sys.argv:
 a=list(csv.DictReader((rep/'Race.csv').open(encoding='utf8')))
 print('races,finishes,slides,recoveries,sides',len(a),*[sum(int(row[k]) for row in a) for k in ['finished','slides','recovered','sides']])
