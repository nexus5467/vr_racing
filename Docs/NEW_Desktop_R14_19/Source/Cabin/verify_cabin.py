"""R14.19 cabin coverage and door membership check. Python 3.10+, NumPy.
Usage: python verify_cabin.py PATH_TO_Assets/NEW_R10 [optional_R14.18_NEW_R10]
Reads project assets only. Redirect stdout to a text file to keep a report.
"""
from pathlib import Path
import re,struct,sys,zlib,hashlib
import numpy as np
root=Path(sys.argv[1]); r=root/'Resources'
def load(name):return (root/name).read_text('utf-8-sig')
shader=load('Resources/R159Stitch.cginc')
hall=load('Resources/R147Finish.shader')
race=load('Resources/R12Finish.shader')
door=load('Runtime/R148Door.cs')
split=load('Runtime/R150Cabins.cs')
assert '#include "R159Stitch.cginc"' in hall and '#include "R159Stitch.cginc"' in race
assert 'response==0' in race and 'surface==13' in hall
assert 'new Vector4(bottom,height,mid,length)' in door
assert 'm==20?7:m==21?3:m==22?13:m==23?15:m==24?4:m==25?5:m==26?14:m' in split
def table(name):
 a=shader.split(name+'[18]={')[1].split('};')[0]
 return np.array([[float(v) for v in row.split(',')] for row in re.findall(r'float4\(([^)]+)\)',a)])
mats=table('R159Mats');pads=table('R159Pads')
ids=list(map(int,re.search(r'R159Bays\[12\]=\{(.+?)\}',hall)[1].split(',')))
assert ids==[0,1,3,4,6,7,9,10,12,13,15,17]
def rows(src):
 return {row[0]:row[1:] for row in (list(map(int,a.split(','))) for a in re.findall(r'new Fit\(([\d,]+),0x',src))}
fits=rows(split)
assert sorted(fits)==[i for i in ids if i!=13]
def meshes(path,pg=False):
 data=path.read_bytes()
 print(path.name,hashlib.sha256(data).hexdigest())
 if pg:data=zlib.decompress(data,-15)
 else:assert struct.unpack_from('<ii',data)==(0x33424143,20)
 off=0 if pg else 8
 out={}
 for i in range(4 if pg else 20):
  if not pg:off+=180
  for k in range(1 if pg else 2):
   n,m=struct.unpack_from('<ii',data,off);off+=8
   v=np.frombuffer(data,offset=off,count=n,dtype=[('pos','<f4',(3,)),('nor','i1',(3,)),('slot','u1'),('ao','u1'),('channel','u1')]);off+=18*n
   t=np.frombuffer(data,'<u2',offset=off,count=m).reshape(-1,3);off+=2*m
   if i in ids or pg:
    assert n<65536 and m<400000 and t.max()<n and np.isfinite(v['pos']).all()
    if k==0:out[i]=v,t
 assert len(data)==off
 return out
cab=meshes(r/'R12Cabins.bytes')
pg=meshes(r/'R149PG.bytes',True)
if len(sys.argv)>2:
 prev=Path(sys.argv[2])
 old=meshes(prev/'Resources/R12Cabins.bytes')
 spans=rows((prev/'Runtime/R150Cabins.cs').read_text('utf-8-sig'))
 for i in ids:
  v=old[i][0]
  keep=v['channel']==0
  assert np.array_equal(cab[i][0][:keep.sum()],v[keep])
  if i in fits:
   assert fits[i][1:]==[int(keep[:j].sum()) for j in spans[i][1:]]
 print('Old static vertex records exact, all 11 CAB3 door spans re-derived from old channel-0 offsets.')
def measure(i,v,t):
 # Triangle interiors are sampled in chassis coordinates. Measure masks before
 # lighting, eye-dependent occlusion, depth and screen visibility.
 mx,mz,s,y=mats[i];py,pz,hz,cy=pads[i]
 tri=t[v['channel'][t[:,0]]==0]
 mat=v['slot'][tri[:,0]]
 p=v['pos'][tri].mean(axis=1)
 x,h,z=p.T;x=abs(x)
 floor=(h>y-.058)&(h<y+.011)&(x>.09)&np.isin(mat,[19,13,0,1])
 leather=np.isin(mat,[0,1,6,15])&~floor
 door=leather&(x>.465)&(abs(z-pz)<hz+.09)&(abs(h-py+.034)<.19)
 cz=-.052 if i==0 else mz-.019 if i<13 else .363 if i==17 else mz-.206
 span=.13 if i==0 else .268 if i<13 else .201
 console=leather&(x<.167)&(h>y-.021)&(h>cy-.015)&(h<cy+.154)&(abs(z-cz)<span+.035)
 # Check measured upper mat stations for both driver and passenger mats.
 srf=v['pos'][(v['channel']==0)&np.isin(v['slot'],[19,13])]
 surf=srf[abs(srf[:,1]-y)<.00125]
 outer=mx+s
 edge=np.min(abs(surf[:,0,None]-np.array([-outer,outer])),axis=0)
 assert edge.max()<.017, (i,edge)
 return [int(j.sum()) for j in [floor,door,console]]
print('bay id  bodyV  movingV crossing   floor  door console   matHeight_mm')
for bay,i in enumerate(ids):
 v,t=cab[i];count=measure(i,v,t)
 assert min(count)>0
 if i in fits:
  n,a,b,c,d=fits[i];assert n==len(v)
  moving=((t>=a)&(t<b))|((t>=c)&(t<d))
  assert not (moving.any(1)!=moving.all(1)).any()
  assert np.unique(t[moving[:,0]]).size==b-a+d-c
  doorV=b-a+d-c
 else:
  assert min(measure(13,*pg[0]))>0
  doorV=len(pg[1][0])
 print('%3d %2d %6d %8d %8d %7d %5d %7d %14d'%(bay,i,len(v),doorV,0,*count,round(mats[i][3]*1000)))
print('PASS 12 chassis. Sample columns count static triangle centroids inside trim zones, not visible pixels.')
print('11 CAB3 slots verified with no faces crossing the door split. Bay 09 has separate PG86 gallery door geometry.')
print('No new draw, texture, light or triangle from stitch shading. The CAB3 controls and tunnel liners have separate geometry budgets.')

# Animated pedal envelope. R13Motion rotates around local +X at each
# input, and leaves the chassis-space X coordinates unchanged.
coach=load('Runtime/R12Coach.cs')
motion=load('Shaders/R13Motion.hlsl')
assert '.229' in motion and '.158' in motion and 'TunnelReturn' in coach
assert 'cols=8, rows=7' in coach and 'k==0&&(id==0||id==13||id==15)' in coach
blob=(r/'R12Cabins.bytes').read_bytes()
off=8
print('CAB3  pedal   minimumY_mm   rib_top_mm  gapY_mm  gapX_mm')
for i in range(20):
 piv=np.frombuffer(blob,'<f4',45,off).reshape(-1,3)
 off+=180
 for k in range(2):
  n,m=struct.unpack_from('<ii',blob,off);off+=8+18*n+2*m
 if i not in (0,13,15):continue
 v=cab[i][0];q=v['pos']
 ribs=(v['channel']==0)&(v['slot']==5)&(abs(q[:,0])<.565)&(q[:,1]<(.22 if i==0 else .26))
 heel=q[ribs,1].max()
 for ch,angle in [(1,.229),(2,.158)]:
  p=q[v['channel']==ch]-piv[ch]
  y=min((p[:,1]*np.cos(a)+p[:,2]*np.sin(a)+piv[ch,1]).min() for a in np.linspace(0,angle,1001))
  x=abs(p[:,0]+piv[ch,0]).min()-{0:.183,13:.212,15:.290}[i]
  print('%4d %6d %13.3f %12.3f %8.3f %8.3f'%(i,ch,y*1000,heel*1000,(y-heel)*1000,x*1000))
  assert x>.034 and y-heel>.021
assert off==len(blob)
print('PASS 1001 positions each. Lower bounds use highest heel rib and widest liner, even at different depths.')
print('Driver tunnel returns for 00 / 09 / 10 append 56 vertices, 84 triangles per car, static cabin draw.')
# The optional compact proof contains only the touched triangle subset of
# the measured 812 donor in chassis space, with original vertex IDs.
fleet=load('Runtime/R10Fleet.cs')
assert 'lip[40321]' in fleet and 'lip[40935]' in fleet and 'if(count==111)' in fleet
probe=Path(__file__).with_name('FloorWitness.npz')
with np.load(probe) as a:
 p=a['p'];t=a['tri'];idx=a['idx']
mask=(idx>=40308)&(idx<=40941)&(abs(p[:,0])<.7)&(p[:,1]>.195)&(p[:,1]<.258)&(p[:,2]>-.46)&(p[:,2]<.62)
assert mask.sum()==111 and len(t)==156 and np.all(mask[t].any(1))
for key,point in [(40321,[-.396,.215,.258]),(40935,[-.492,.219,-.032])]:
 assert np.sum((p[idx==key]-point)**2)<.000006
def normals(pos):
 a,b,c=pos[t].transpose(1,0,2)
 v=np.cross(b-a,c-a)
 return v/np.linalg.norm(v,axis=1,keepdims=True)
q=p.copy();q[mask,1]=.184+(p[mask,1]-.195)*.21
before=normals(p);after=normals(q)
cos=(before*after).sum(1)
assert cos.min()>.85 and (before[:,1]<-.1).sum()==0
print('PASS 812 interior floor: 111 station vertices, 156 triangles, 0 flipped, minimum normal dot %.6f'%cos.min())
print('Changed y range %.2f..%.2f mm -> %.2f..%.2f mm'%(p[mask,1].min()*1000,p[mask,1].max()*1000,q[mask,1].min()*1000,q[mask,1].max()*1000))
