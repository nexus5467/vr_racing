"""Offline diagnostics. Off/on captures are two separate frames, not exact lockstep."""
from pathlib import Path
from PIL import Image
import numpy as np,json
here=Path(__file__).resolve().parent
root=here if here.name=='QA' else here.parents[1]/'VR_Art/R14_38_NEW/QA'
rep=root.parent/'Reports'
def rgb(name):return np.array(Image.open(root/(name+'.png')).convert('RGB'),int)
data={}
a=rgb('NoRefraction'); b=rgb('GlassOn')
assert a.shape==b.shape==(1080,1920,3)
err=np.abs(a-b).max(axis=2)
for label,x,y,X,Y in [('glass',472,314,912,497),('glassLower',729,463,991,555),('floor',6,32,186,215),('full',0,0,1920,1080)]:
 q=err[y:Y,x:X]
 data[label]=dict(size=int(q.size),changed=int((q>2).sum()),mean=float(q.mean()),max=int(q.max()))
atlas=rgb('Survey')
assert atlas.shape==(384,576,3)
data['faces']=[]
for j in range(2):
 for i in range(3):
  x=atlas[j*192:(j+1)*192,i*192:(i+1)*192,:]
  assert float(x.std())>.6
  data['faces'].append([float(x.mean()),float(x.std()),int(x.max())])
print(json.dumps(data,indent=1))
dst=rep/'Survey178.json'
if here==root:assert data==json.loads(dst.read_text('utf8'))
else:dst.write_bytes((json.dumps(data,indent=2)+'\n').encode())
