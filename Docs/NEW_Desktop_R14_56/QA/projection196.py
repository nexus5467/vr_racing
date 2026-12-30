# NEW R14.56. Reproduce the projection used by the two HUDs with the identical team route.
from pathlib import Path
import math, struct, hashlib, json, sys
path=Path(sys.argv[1]);raw=path.read_bytes()
assert len(raw)==4+11298*20+851*12 and raw[:4]==b'R164'
def sample(s,alt=False):
 i=math.floor(s/2)
 p=4+11298*20+12*(i-7338) if alt else 4+i*20
 if alt and not 14676<s<16376:return sample(s)
 def coordinate(axis):
  a=struct.unpack_from('<f',raw,p+axis)[0]
  b=struct.unpack_from('<f',raw,p+axis+(12 if alt else 20))[0]
  return a+(b-a)*(s/2-i)
 return [coordinate(0),coordinate(8)]
def chart(before):
 a,b=(13296,18090) if before else (14496,16496)
 n=math.ceil((b-a)/8)
 if before:b-=2
 line=[sample(a+(b-a)*j/n) for j in range(n+1)]
 fork=[sample(14676+1700*j/220,True) for j in range(221)]
 xmin=min(x for x,y in line+fork); xmax=max(x for x,y in line+fork)
 ymin=min(y for x,y in line+fork); ymax=max(y for x,y in line+fork)
 size=min(194/(xmax-xmin),152/(ymax-ymin)) if not before else 188/max(40,xmax-xmin,ymax-ymin)
 w,h=(200,198) if before else (224,182)
 sx,sy=(200/224,198/224) if before else (1,1)
 def xy(pt):
  return [round(112+(pt[0]-(xmin+xmax)/2)*size*sx,3),round(100-(pt[1]-(ymax+ymin)/2)*size*sy,3)]
 dots=[[s,xy(sample(s)),xy(sample(s,True))] for s in range(14676,16377,2)]
 return dict(bounds=[a,b],size=[w,h],line=list(map(xy,line)),fork=list(map(xy,fork)),dots=dots)
peak=max((math.dist(sample(s),sample(s,True)),s) for s in range(14676,16377,2))
old,new=chart(True),chart(False)
i=(peak[1]-14676)//2
width=[round(math.dist(*c['dots'][i][1:]),3) for c in (old,new)]
summary=dict(route=hashlib.sha256(raw).hexdigest(),peak=peak[1],distance=round(peak[0],3),separation=width,
 ratio=round(width[1]/width[0],3),progress=[round((22094.41-18090)/(end-18090)*100,3) for end in [22594,22094.41]])
print(summary)
out=Path(__file__).resolve().parents[1]/'Reports/Projection.json'
out.write_text(json.dumps([summary,old,new],separators=(',',':'))+'\n',encoding='utf8')
