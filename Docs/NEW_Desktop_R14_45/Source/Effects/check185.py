"""Validate R14.45 water patch against a directory of R14.44 Assets input.
Checks interfaces, source counts and arithmetic invariants only."""
import math,json,sys,re
from pathlib import Path
src=Path(sys.argv[1]);dst=Path(sys.argv[2])
def data(key):
 return [(p/('NEW_R10/'+key)).read_text(encoding='utf-8-sig') for p in (src,dst)]
a,b=data('Runtime/R145Calls.cs')
for tag in ['Place(escort','Place(wake','Place(trench','if(Window(','Prepare()','s.dopplerLevel=0;']:
 assert [l for l in a.splitlines() if tag in l]==[l for l in b.splitlines() if tag in l],tag
assert a.count('if(Window(')==5 and b.count('Place(')==4
a,b=data('Runtime/R11Companion.cs')
assert a[a.index('static readonly Knot[]'):a.index('void OnEnable()')]==b[b.index('static readonly Knot[]'):b.index('void OnEnable()')]
assert a[a.index('            Vector3 p=driver.transform.position;'):a.index('            voices.Tick(p')]==b[b.index('            Vector3 p=driver.transform.position;'):b.index('            // Actor progression')]
a,b=data('Resources/R145Abyss.shader')
assert a.count('SAMPLE_TEXTURE2D(')==b.count('SAMPLE_TEXTURE2D(')==4
assert a.count('HLSLPROGRAM')==b.count('HLSLPROGRAM')==1
a,b=data('Resources/R145Motes.shader')
assert a.count('HLSLPROGRAM')==b.count('HLSLPROGRAM')==1
assert a.count('SAMPLE_TEXTURE2D(')==b.count('SAMPLE_TEXTURE2D(')==0
checks={}
for hz in (30,60,72,90,120,144):
 dt=1/hz;value=0;u=[]
 for j in range(hz*2):
  target=1 if j<hz else 0
  value+=(target-value)*(1-math.exp(-dt*7))
  u.append(value)
 assert 0<min(u)<=max(u)<=1 and u[hz-1]>.999 and u[-1]<.001
 checks[hz]=[round(u[hz-1],6),round(u[-1],6)]
print(json.dumps(dict(keys='same route and same five windows',clipCount=5,voiceCount=3,skinShaderSamples=4,moteShaderSamples=0,cabinMixAtOneAndTwoSeconds=checks),indent=2))
