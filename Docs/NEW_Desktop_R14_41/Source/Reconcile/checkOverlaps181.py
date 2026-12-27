from pathlib import Path
import struct, sys
import numpy as np
from collections import Counter
assets=Path(sys.argv[1])/'NEW_R10/Resources'
def stream(name='R10Places'):
 raw=(assets/(name+'.bytes')).read_bytes()
 at=0
 while at<len(raw):
  k,count,index=struct.unpack_from('<iii',raw,at);at+=12
  v=np.frombuffer(raw,'<f4',count*7,offset=at).reshape(-1,7)
  at+=28*count
  indices=np.frombuffer(raw,'<i4',index,offset=at).reshape(-1,3)
  at+=4*index
  yield k,v,indices
 assert at==len(raw)

def entries():
 idx=0
 for k,v,t in stream():
  if k!=5:continue
  panes=v[v[:,6].astype(int)==26].reshape(-1,4,7)
  groups=np.flatnonzero(np.ptp(panes[:,:,1],axis=1)<1.86)
  for f,g in zip(groups,[*groups[1:],len(panes)]):
   q=panes[f:g]
   door=(q[0,0,:3]+q[0,2,:3])*.5;normal=q[0,0,3:6];side=np.array([-normal[2],0,normal[0]])
   corners=q[:,:,:3].reshape(-1,3)@side
   width=np.ptp(corners);center=door+(.5*(corners.min()+corners.max())-door@side)*side
   key=int(round(float(door[0])*10))*10000+int(round(float(door[2])*10))
   kind=(key*13^(key>>4)^(key>>10))%8
   yield idx,key,kind,width,center,normal,side,v,t,door
   idx+=1

import re
r05=Path(sys.argv[1])/'NEW_R05'
text=(r05/'Prefabs/NEW_R05_City.prefab').read_text(encoding='utf-8-sig')
records=[]
for obj in text.split('--- !u!1 &')[1:]:
 name=re.search(r'  m_Name: (\S+)',obj).group(1)
 if not name.startswith('Shop'):continue
 def param(k):return np.array(list(map(float,re.findall(r': ([-+e.\d]+)',re.search(r'  m_Local'+k+r': (.*)',obj).group(1)))))
 x,y,z,w=param('Rotation')
 rotation=np.array([[1-2*y*y,0,2*w*y],[0,1,0],[-2*w*y,0,1-2*y*y]])
 position=param('Position')
 records.append((name,position,rotation))
print('shops',len(records))

g={}
def geom(name):
 key=name.split('_')[0]
 if key not in g:
  p=(r05/'Geometry'/(key+'.asset')).read_text(encoding='utf-8-sig')
  tris=np.frombuffer(bytes.fromhex(re.search('m_IndexBuffer: ([a-f0-9]+)',p).group(1)),dtype='<u2').reshape(-1,3)
  verts=np.frombuffer(bytes.fromhex(re.search('_typelessdata: ([a-f0-9]+)',p).group(1)),dtype='<f4').reshape(-1,6)
  g[key]=verts[:,:3][tris].astype('d')
 return g[key]
def hits(name,pos,r,c,n,s,w):
 tri=geom(name)
 p=(tri@r.T)+pos
 # parallel eye rays into the outward-facing facade across 5x7 cells.
 rel=(p-c)
 X=rel@s;Y=p[:,:,1];Z=rel@n
 out=[];depths=[]
 Xmin=X.min(axis=1);Xmax=X.max(axis=1);Ymin=Y.min(axis=1);Ymax=Y.max(axis=1)
 for height in [3.8,4.35,4.89,5.66,6.2]:
  count=0
  for x in np.linspace(-.48*w,.48*w,11):
   choices=(Xmin<=x)&(Xmax>=x)&(Ymin<=height)&(Ymax>=height)
   xx=X[choices];yy=Y[choices];zz=Z[choices]
   a=xx[:,1]-xx[:,0];b=xx[:,2]-xx[:,0];e=yy[:,1]-yy[:,0];f=yy[:,2]-yy[:,0]
   det=a*f-b*e;u=x-xx[:,0];v=height-yy[:,0]
   dx=np.where(abs(det)>1e-7,det,1)
   s1=(u*f-v*b)/dx;s2=(a*v-u*e)/dx
   d=zz[:,0]+(zz[:,1]-zz[:,0])*s1+(zz[:,2]-zz[:,0])*s2
   keep=(abs(det)>1e-7)&(s1>=0)&(s2>=0)&(s1+s2<=1)&(d>(.18 if height>5.5 else .02))&(d<4)
   if np.any(keep):count+=1;depths.append(max(d[keep]))
  out.append(count)
 return out,max(depths) if depths else 0

import csv
root=Path(__file__).resolve().parent
issues={}
report=[]
for i,key,h,w,c,n,s,v,t,d in entries():
 found=[]
 for name,pos,r in records:
  if np.linalg.norm(pos-c)>10: continue
  out,dep=hits(name,pos,r,c,n,s,w)
  if sum(out)==0:continue
  found.append(name)
  issues[name]=pos
  report.append([i,key,h,name,*out,round(float(dep),4)])
 if not found: report.append([i,key,h,'',0,0,0,0,0,0])
with (root/'Conflicts181.csv').open('w',encoding='utf-8',newline='') as f:
 writer=csv.writer(f,lineterminator='\n')
 writer.writerow('slot entry type old y3_80 y4_35 y4_89 y5_66 y6_20 furthest_m'.split())
 writer.writerows(report)
assert len({row[0] for row in report})==68
print(len(issues),'old overlaps',len({r[0] for r in report if r[3]}),'affected out of 68')
print(','.join(sorted(issues)))
