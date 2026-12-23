"""Extract the PG86 static display kit from the playable PG86. Dimensions in mm for trim."""
import sys,struct,zlib
from pathlib import Path
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from forms import Tool,ring2,Hide,Rim,Velvet,Stitch,Edge,Accent,Black,Metal,Red,curve,rx
p=Path(sys.argv[1])
fmt=np.dtype([('x','<f4',3),('normal','i1',3),('mat','u1'),('ao','u1'),('link','u1')])
def seats():
 tool=Tool()
 for sign in (1,-1):
  x=332*sign
  # Rounded foam and separate inset pads fit over the original seats.
  t=tool.at((x,0,0))
  def back(profile,mat,r=32):
   rows=[]
   for y,z,width,depth in profile:
    a,b=ring2(width,depth,r,5).T
    rows.append(np.c_[a,np.full(len(a),y),z-b])
   t.loft(rows,mat)
  back([(323,-95,370,138),(368,-114,400,175),(513,-168,411,184),(665,-211,398,178),(823,-255,398,184),(941,-309,398,172),(1000,-341,335,166),(1036,-354,213,146)],Rim)
  back([(994,-359,172,133),(1048,-367,224,134),(1141,-376,202,128),(1171,-378,169,110),(1177,-378,142,87)],Hide,38)
  a=t.at((0,417,-17),rx(.344))
  a.slab((0,0,0),234,38,389,Velvet,15,8,4)
  for j in range(6):
   y=426+j*91
   z=-22-j*34
   back([(y,z-26,229,44),(y+8,z-22,246,62),(y+38,z-28,253,64),(y+75,z-42,247,61),(y+91,z-53,237,43)],Velvet,19)
  for side in (-1,1):
   stripe=curve([(side*138,403,-35),(side*150,637,-88),(side*159,866,-189),(side*116,997,-274)],19)
   t.sweep(stripe,5,Accent,8)
   t.seam(stripe+np.array([side*8,-1,-2]),1.25)
   q=t.at((side*156,0,0))
   rail=[]
   for z,y,w,h in [(-160,372,72,121),(-96,405,106,191),(45,409,101,161),(246,430,91,155),(342,439,84,146),(369,434,67,115),(379,423,52,82)]:
    v=ring2(w,h,28,4);rail.append(np.c_[v[:,0],v[:,1]+y,np.full(len(v),z)])
   q.loft(rail,Hide)
   q.sweep(curve([(side*27,488,-84),(side*25,477,66),(side*25,515,265),(side*20,479,370)]),3,Accent,7)
  for j in range(5):
   z=-52+88*j;y=407+j*14
   t.loft([np.c_[u[:,0],u[:,1]+cy,np.full(len(u),cz)] for cz,cy,u in [(z,y,ring2(237,49,19,4)),(z+12,y+2,ring2(249,66,21,4)),(z+63,y+10,ring2(249,66,21,4)),(z+86,y+12,ring2(237,51,19,4))]],Velvet)
  for j in range(3):
   t.bar((-26+17*j,1086,-298),(-13+17*j,1117,-301),3.4,Accent,6)
  t.slab((-sign*217,414,8),36,62,53,Black,8,3)
  t.slab((-sign*217,436,6),31,17,9,Red,3,1)
 v,f,n,k=tool.b.finish()
 data=np.zeros(len(v),dtype=fmt)
 data['x']=v*.001;data['normal']=np.rint(n*127).astype('i1');data['mat']=k;data['ao']=226
 return data,f
def readset():
 with open(p/'R12Cabins.bytes','rb') as stream:
  assert struct.unpack('<ii',stream.read(8))==(0x33424143,20)
  for i in range(14):
   stream.read(180)
   for j in range(2):
    n,l=struct.unpack('<ii',stream.read(8))
    a=np.frombuffer(stream.read(n*18),fmt)
    f=np.frombuffer(stream.read(l*2),'<u2').reshape(-1,3)
    if i==13:yield a,f
def facepack(a,faces):
 idx,rev=np.unique(faces.ravel(),return_inverse=True)
 x=a[idx];ix=rev.ravel()
 assert len(idx)<65535 and ix.size>0
 print(len(idx),len(ix)//3)
 return struct.pack('<ii',len(idx),len(ix))+x.tobytes()+ix.astype('<u2').tobytes()
(a,f),(wheel,wf)=readset()
# Move only whole components attached to the driver's door, never half a switch.
t=f.astype('i4')
g=coo_matrix((np.ones(t.size),(t.ravel(),np.roll(t,1,axis=1).ravel())),(len(a),len(a)))
size,index=connected_components(g,directed=False)
centres=np.zeros((size,3));np.add.at(centres,index,a['x']);centres/=np.bincount(index)[:,None]
x,y,z=centres[index[t[:,0]]].T
door=(x>.562)&(y>.395)&(y<.9)&(z<.414)&(z>-.42)
payload=facepack(a,f[~door])+facepack(a,f[door])+facepack(wheel,wf)+facepack(*seats())
(p/'R149PG.bytes').write_bytes(zlib.compress(payload,7,wbits=-15))
