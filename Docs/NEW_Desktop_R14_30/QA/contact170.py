from pathlib import Path
import csv,json,sys,re,gzip
work=Path(__file__).resolve().parent
export=work.name!='QA'
d=(work/'../../VR_Art/R14_30_NEW').resolve() if export else work.parent
cases=['Impact170WildRearPark','Impact170WildCounterOuterSidePark','Impact170WildLightSidePark','Impact170HeavyWildProRearPark','Impact170CycleWildCounterOuterSidePark','Impact170WildProLightChainRearPark','Impact170HeavyWildProSidePark','Impact170CycleWildOuterSidePark']
def line(t,key):
 return dict(x.split('=',1) for x in next(l for l in t.splitlines() if l.startswith(key)).split() if '=' in x)
rows=[]
for c in cases:
 p=d/'Reports'/(c+'.txt')
 if export:
  t=(work/(c+'.log')).read_text('utf8',errors='replace')
  assert not re.search('^FAIL |Exception:|Shader error',t,re.M),c
  p.write_bytes(('\n'.join(l.rstrip() for l in t.splitlines() if l.startswith(('STAGE ','R164 RESULT','R164 DOCK','R165 DATA','R166 HIT','R167 ROAD','R170 DATA','ROUND BENCH')))+'\n').encode())
 t=p.read_text('utf8')
 assert 'ROUND BENCH done=True' in t
 z=line(t,'R165 DATA');w=line(t,'R170 DATA');p0=line(t,'R164 RESULT');h=line(t,'R166 HIT')
 assert z['parked']=='True' and z['end']==z['field']=='8' and p0['valid']=='True' and p0['splits']=='7'
 assert p0['finished']=='True' and p0['park']=='True' and p0['isolated']=='True' and p0['practice']=='False'
 assert h['mode']=='2' and h['slides']==h['recoveries']
 rows.append([c,w['mode'],p0['level'],p0['P'],w['checks'],w['yields']]+[int(h[k]) for k in 'sides rears rubs carhits slides recoveries'.split()])
with (d/'Reports/Impact.csv').open('w',encoding='utf8',newline='') as f:
 wr=csv.writer(f,lineterminator='\n');wr.writerow('case weather difficulty rank checks yields sides rears rubs aiHits slides recoveries'.split());wr.writerows(rows)
print('completed',len(rows),'hits totals', [sum(x[i] for x in rows) for i in range(6,12)])
